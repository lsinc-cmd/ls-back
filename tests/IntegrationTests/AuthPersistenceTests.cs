using LsBack.Application.Auth.Abstractions;
using LsBack.Application.Auth.Models;
using LsBack.Application.Auth.UseCases;
using LsBack.Domain.Auth;
using LsBack.Domain.Users;
using LsBack.Infrastructure.Postgres.Auth;
using LsBack.Infrastructure.Postgres.Persistence;
using LsBack.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LsBack.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class AuthPersistenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private static readonly VerificationPolicy VerificationPolicy = new(
        TimeSpan.FromMinutes(15),
        TimeSpan.FromSeconds(60),
        5,
        5);

    private static readonly TokenPolicy TokenPolicy = new(
        TimeSpan.FromMinutes(15),
        TimeSpan.FromDays(30));

    private readonly PostgresFixture _fixture;
    private readonly FakeVerificationCodeHasher _codeHasher = new();

    public AuthPersistenceTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Second_active_code_for_same_user_violates_partial_unique_index()
    {
        var user = NewUser(UniqueEmail());

        await using var dbContext = _fixture.CreateDbContext();
        dbContext.Users.Add(user);
        dbContext.EmailVerificationCodes.Add(NewCode(user.Id, "hash-a"));
        await dbContext.SaveChangesAsync();

        dbContext.EmailVerificationCodes.Add(NewCode(user.Id, "hash-b"));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);

        Assert.Equal("23505", postgresException.SqlState);
        Assert.Equal("ux_evc_one_active_per_user", postgresException.ConstraintName);
    }

    [Fact]
    public async Task New_active_code_succeeds_after_previous_code_is_superseded()
    {
        var user = NewUser(UniqueEmail());

        await using (var seed = _fixture.CreateDbContext())
        {
            seed.Users.Add(user);
            seed.EmailVerificationCodes.Add(NewCode(user.Id, "hash-a"));
            await seed.SaveChangesAsync();
        }

        await using var dbContext = _fixture.CreateDbContext();
        var repository = new EmailVerificationCodeRepository(dbContext);

        await repository.SupersedeActiveAsync(user.Id, Now.AddMinutes(1), CancellationToken.None);

        dbContext.EmailVerificationCodes.Add(NewCode(user.Id, "hash-b"));
        await dbContext.SaveChangesAsync();

        await using var verify = _fixture.CreateDbContext();
        var codes = await verify.EmailVerificationCodes
            .Where(code => code.UserId == user.Id)
            .ToListAsync();

        Assert.Equal(2, codes.Count);
        Assert.Single(codes, code => code.Status == VerificationCodeStatus.Active);
        Assert.Single(codes, code => code.Status == VerificationCodeStatus.Superseded);
    }

    [Fact]
    public async Task Two_users_can_each_have_one_active_code()
    {
        var first = NewUser(UniqueEmail());
        var second = NewUser(UniqueEmail());

        await using var dbContext = _fixture.CreateDbContext();
        dbContext.Users.AddRange(first, second);
        dbContext.EmailVerificationCodes.AddRange(
            NewCode(first.Id, "hash-a"),
            NewCode(second.Id, "hash-b"));

        await dbContext.SaveChangesAsync();

        await using var verify = _fixture.CreateDbContext();
        var firstActive = await verify.EmailVerificationCodes
            .CountAsync(code => code.UserId == first.Id && code.Status == VerificationCodeStatus.Active);
        var secondActive = await verify.EmailVerificationCodes
            .CountAsync(code => code.UserId == second.Id && code.Status == VerificationCodeStatus.Active);

        Assert.Equal(1, firstActive);
        Assert.Equal(1, secondActive);
    }

    [Fact]
    public async Task Duplicate_email_insert_violates_unique_index()
    {
        var email = UniqueEmail();

        await using var dbContext = _fixture.CreateDbContext();
        dbContext.Users.Add(NewUser(email));
        await dbContext.SaveChangesAsync();

        dbContext.Users.Add(NewUser(email));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);

        Assert.Equal("23505", postgresException.SqlState);
        Assert.Equal("ux_users_email", postgresException.ConstraintName);
    }

    [Fact]
    public async Task Unit_of_work_surfaces_duplicate_email_exception()
    {
        var email = UniqueEmail();

        await using (var seed = _fixture.CreateDbContext())
        {
            seed.Users.Add(NewUser(email));
            await seed.SaveChangesAsync();
        }

        await using var dbContext = _fixture.CreateDbContext();
        var unitOfWork = new EfUnitOfWork(dbContext);
        var users = new UserRepository(dbContext);

        await Assert.ThrowsAsync<DuplicateEmailException>(() =>
            unitOfWork.ExecuteAsync(async ct =>
            {
                await users.AddAsync(NewUser(email), ct);
                return true;
            }, CancellationToken.None));

        await using var verify = _fixture.CreateDbContext();
        Assert.Equal(1, await verify.Users.CountAsync(user => user.Email == email));
    }

    [Fact]
    public async Task Failed_validate_email_attempt_is_persisted()
    {
        var user = NewUser(UniqueEmail());
        var code = NewCode(user.Id, _codeHasher.Hash("123456"));

        await using (var seed = _fixture.CreateDbContext())
        {
            seed.Users.Add(user);
            seed.EmailVerificationCodes.Add(code);
            await seed.SaveChangesAsync();
        }

        await using var dbContext = _fixture.CreateDbContext();
        var useCase = new ValidateEmailUseCase(
            new UserRepository(dbContext),
            new EmailVerificationCodeRepository(dbContext),
            new EfUnitOfWork(dbContext),
            _codeHasher,
            new ManualTimeProvider(Now.AddMinutes(1)),
            VerificationPolicy);

        var result = await useCase.ExecuteAsync(
            new ValidateEmailCommand(user.Email, "000000"), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.InvalidCode, result.Status);

        await using var verify = _fixture.CreateDbContext();
        var storedCode = await verify.EmailVerificationCodes.SingleAsync(stored => stored.Id == code.Id);
        var storedUser = await verify.Users.SingleAsync(stored => stored.Id == user.Id);

        Assert.Equal(1, storedCode.Attempts);
        Assert.Equal(VerificationCodeStatus.Active, storedCode.Status);
        Assert.Null(storedUser.EmailVerifiedAt);
    }

    [Fact]
    public async Task Refresh_rotation_persists_revocation_and_replacement()
    {
        var generator = new RefreshTokenGenerator();
        var rawToken = generator.Generate();
        var oldHash = generator.Hash(rawToken);
        var user = NewUser(UniqueEmail(), verified: true);

        await using (var seed = _fixture.CreateDbContext())
        {
            seed.Users.Add(user);
            seed.RefreshTokens.Add(RefreshToken.Create(user.Id, oldHash, Now, TokenPolicy.RefreshTokenLifetime));
            await seed.SaveChangesAsync();
        }

        var now = Now.AddHours(1);

        await using var dbContext = _fixture.CreateDbContext();
        var useCase = CreateRefreshTokenUseCase(dbContext, now, generator);

        var result = await useCase.ExecuteAsync(
            new RefreshTokenCommand(rawToken), CancellationToken.None);

        Assert.Equal(RefreshTokenStatus.Succeeded, result.Status);

        var newHash = generator.Hash(result.Tokens!.RefreshToken);

        await using var verify = _fixture.CreateDbContext();
        var storedOld = await verify.RefreshTokens.SingleAsync(token => token.TokenHash == oldHash);
        var storedNew = await verify.RefreshTokens.SingleAsync(token => token.TokenHash == newHash);

        Assert.Equal(now, storedOld.RevokedAt);
        Assert.Equal(storedNew.Id, storedOld.ReplacedByTokenId);
        Assert.Null(storedNew.RevokedAt);
        Assert.Equal(user.Id, storedNew.UserId);
    }

    [Fact]
    public async Task Second_concurrent_rotation_of_same_token_cannot_succeed()
    {
        var generator = new RefreshTokenGenerator();
        var rawToken = generator.Generate();
        var oldHash = generator.Hash(rawToken);
        var user = NewUser(UniqueEmail(), verified: true);

        await using (var seed = _fixture.CreateDbContext())
        {
            seed.Users.Add(user);
            seed.RefreshTokens.Add(RefreshToken.Create(user.Id, oldHash, Now, TokenPolicy.RefreshTokenLifetime));
            await seed.SaveChangesAsync();
        }

        var now = Now.AddHours(1);

        await using var firstContext = _fixture.CreateDbContext();
        await using var firstTransaction = await firstContext.Database.BeginTransactionAsync();
        var firstRepository = new RefreshTokenRepository(firstContext);
        var lockedToken = await firstRepository.FindByHashForUpdateAsync(oldHash, CancellationToken.None);

        Assert.NotNull(lockedToken);

        var replacement = RefreshToken.Create(user.Id, generator.Hash(generator.Generate()), now, TokenPolicy.RefreshTokenLifetime);
        await firstRepository.AddAsync(replacement, CancellationToken.None);
        lockedToken.Revoke(now, replacement.Id);

        await using var secondContext = _fixture.CreateDbContext();
        var secondRotation = CreateRefreshTokenUseCase(secondContext, now, generator)
            .ExecuteAsync(new RefreshTokenCommand(rawToken), CancellationToken.None);

        await Task.Delay(TimeSpan.FromMilliseconds(500));

        Assert.False(secondRotation.IsCompleted);

        await firstContext.SaveChangesAsync();
        await firstTransaction.CommitAsync();

        var secondResult = await secondRotation.WaitAsync(TimeSpan.FromSeconds(15));

        Assert.Equal(RefreshTokenStatus.InvalidToken, secondResult.Status);

        await using var verify = _fixture.CreateDbContext();
        var tokens = await verify.RefreshTokens
            .Where(token => token.UserId == user.Id)
            .ToListAsync();

        Assert.Equal(2, tokens.Count);
        Assert.Single(tokens, token => token.TokenHash == oldHash && token.RevokedAt is not null);
        Assert.Single(tokens, token => token.TokenHash == replacement.TokenHash && token.RevokedAt is null);
    }

    private RefreshTokenUseCase CreateRefreshTokenUseCase(
        AppDbContext dbContext,
        DateTimeOffset now,
        IRefreshTokenGenerator generator)
    {
        return new RefreshTokenUseCase(
            new UserRepository(dbContext),
            new RefreshTokenRepository(dbContext),
            new EfUnitOfWork(dbContext),
            new FakeAccessTokenGenerator(),
            generator,
            new ManualTimeProvider(now),
            TokenPolicy);
    }

    private static string UniqueEmail()
    {
        return $"user-{Guid.NewGuid():N}@example.com";
    }

    private static User NewUser(string email, bool verified = false)
    {
        var user = User.Create("Ana", email, "password-hash", Now);

        if (verified)
        {
            user.MarkEmailVerified(Now);
        }

        return user;
    }

    private static EmailVerificationCode NewCode(Guid userId, string codeHash)
    {
        return EmailVerificationCode.Create(userId, codeHash, Now, TimeSpan.FromMinutes(15));
    }
}
