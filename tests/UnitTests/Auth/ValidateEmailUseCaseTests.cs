using LsBack.Application.Auth.Models;
using LsBack.Application.Auth.UseCases;
using LsBack.Domain.Auth;
using LsBack.UnitTests.Auth.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace LsBack.UnitTests.Auth;

public class ValidateEmailUseCaseTests
{
    private const string Email = "user@example.com";
    private const string Code = "123456";

    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeUserRepository _users = new();
    private readonly FakeEmailVerificationCodeRepository _codes = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeVerificationCodeHasher _codeHasher = new();
    private readonly FakeTimeProvider _time = new(Now);

    private ValidateEmailUseCase CreateUseCase()
    {
        return new ValidateEmailUseCase(
            _users,
            _codes,
            _unitOfWork,
            _codeHasher,
            _time,
            AuthTestData.VerificationPolicy);
    }

    [Fact]
    public async Task ExecuteAsync_with_correct_code_marks_code_used_and_user_verified()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var code = AuthTestData.CreateCode(user.Id, _codeHasher.Hash(Code), Now);
        _users.Seed(user);
        _codes.Seed(code);

        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand(Email, Code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.Verified, result.Status);
        Assert.Equal(VerificationCodeStatus.Used, code.Status);
        Assert.Equal(Now, code.UsedAt);
        Assert.Equal(1, code.Attempts);
        Assert.Equal(Now, user.EmailVerifiedAt);
        Assert.Equal(1, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_wrong_code_increments_attempts_and_returns_invalid_code()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var code = AuthTestData.CreateCode(user.Id, _codeHasher.Hash(Code), Now);
        _users.Seed(user);
        _codes.Seed(code);

        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand(Email, "000000"), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.InvalidCode, result.Status);
        Assert.Equal(1, code.Attempts);
        Assert.Equal(VerificationCodeStatus.Active, code.Status);
        Assert.Null(user.EmailVerifiedAt);
    }

    [Fact]
    public async Task ExecuteAsync_after_five_failed_attempts_rejects_the_correct_code()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var code = AuthTestData.CreateCode(user.Id, _codeHasher.Hash(Code), Now);
        _users.Seed(user);
        _codes.Seed(code);

        var useCase = CreateUseCase();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await useCase.ExecuteAsync(
                new ValidateEmailCommand(Email, "000000"), CancellationToken.None);

            Assert.Equal(ValidateEmailStatus.InvalidCode, failed.Status);
        }

        var result = await useCase.ExecuteAsync(
            new ValidateEmailCommand(Email, Code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.InvalidCode, result.Status);
        Assert.Equal(5, code.Attempts);
        Assert.Equal(VerificationCodeStatus.Active, code.Status);
        Assert.Null(user.EmailVerifiedAt);
    }

    [Fact]
    public async Task ExecuteAsync_with_expired_code_returns_invalid_code_without_counting_an_attempt()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var expiredAt = Now - AuthTestData.VerificationPolicy.CodeLifetime - TimeSpan.FromSeconds(1);
        var code = AuthTestData.CreateCode(user.Id, _codeHasher.Hash(Code), expiredAt);
        _users.Seed(user);
        _codes.Seed(code);

        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand(Email, Code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.InvalidCode, result.Status);
        Assert.Equal(0, code.Attempts);
        Assert.Null(user.EmailVerifiedAt);
    }

    [Fact]
    public async Task ExecuteAsync_with_used_code_returns_invalid_code()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var code = AuthTestData.CreateCode(user.Id, _codeHasher.Hash(Code), Now);
        code.MarkUsed(Now - TimeSpan.FromMinutes(1));
        _users.Seed(user);
        _codes.Seed(code);

        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand(Email, Code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.InvalidCode, result.Status);
        Assert.Equal(0, code.Attempts);
        Assert.Null(user.EmailVerifiedAt);
    }

    [Fact]
    public async Task ExecuteAsync_with_superseded_code_returns_invalid_code()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var code = AuthTestData.CreateCode(user.Id, _codeHasher.Hash(Code), Now);
        code.Supersede();
        _users.Seed(user);
        _codes.Seed(code);

        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand(Email, Code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.InvalidCode, result.Status);
        Assert.Equal(0, code.Attempts);
        Assert.Null(user.EmailVerifiedAt);
    }

    [Fact]
    public async Task ExecuteAsync_with_unknown_email_returns_invalid_code()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand("missing@example.com", Code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.InvalidCode, result.Status);
        Assert.Empty(_users.Users);
        Assert.Empty(_codes.Codes);
    }

    [Fact]
    public async Task ExecuteAsync_with_already_verified_user_returns_invalid_code()
    {
        _users.Seed(AuthTestData.CreateUser(Email, "hashed", Now, verified: true));

        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand(Email, Code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.InvalidCode, result.Status);
        Assert.Equal(1, _unitOfWork.Executions);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("12345a")]
    [InlineData("1234567")]
    [InlineData("")]
    public async Task ExecuteAsync_with_malformed_code_returns_validation_error(string code)
    {
        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand(Email, code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("code", errors.Fields.Keys);
        Assert.Equal(0, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_invalid_email_returns_validation_error()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new ValidateEmailCommand("not-an-email", Code), CancellationToken.None);

        Assert.Equal(ValidateEmailStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("email", errors.Fields.Keys);
        Assert.Equal(0, _unitOfWork.Executions);
    }
}
