using LsBack.Application.Auth.Models;
using LsBack.Application.Auth.UseCases;
using LsBack.Domain.Auth;
using LsBack.UnitTests.Auth.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace LsBack.UnitTests.Auth;

public class ResendEmailValidationCodeUseCaseTests
{
    private const string Email = "user@example.com";

    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeUserRepository _users = new();
    private readonly FakeEmailVerificationCodeRepository _codes = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeVerificationCodeGenerator _codeGenerator = new("777777");
    private readonly FakeVerificationCodeHasher _codeHasher = new();
    private readonly FakeEmailSender _sender = new();
    private readonly FakeTimeProvider _time = new(Now);

    private ResendEmailValidationCodeUseCase CreateUseCase()
    {
        return new ResendEmailValidationCodeUseCase(
            _users,
            _codes,
            _unitOfWork,
            _codeGenerator,
            _codeHasher,
            _sender,
            _time,
            AuthTestData.VerificationPolicy);
    }

    [Fact]
    public async Task ExecuteAsync_with_unknown_email_returns_accepted_without_creating_a_code()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new ResendEmailValidationCodeCommand("missing@example.com"), CancellationToken.None);

        Assert.Equal(ResendStatus.Accepted, result.Status);
        Assert.Empty(_codes.Codes);
        Assert.Empty(_sender.Sent);
        Assert.Equal(1, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_verified_email_returns_accepted_without_creating_a_code()
    {
        _users.Seed(AuthTestData.CreateUser(Email, "hashed", Now, verified: true));

        var result = await CreateUseCase().ExecuteAsync(
            new ResendEmailValidationCodeCommand(Email), CancellationToken.None);

        Assert.Equal(ResendStatus.Accepted, result.Status);
        Assert.Empty(_codes.Codes);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ExecuteAsync_within_cooldown_returns_accepted_without_creating_or_sending_a_code()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var existing = AuthTestData.CreateCode(
            user.Id, _codeHasher.Hash("111111"), Now - TimeSpan.FromSeconds(30));
        _users.Seed(user);
        _codes.Seed(existing);

        var result = await CreateUseCase().ExecuteAsync(
            new ResendEmailValidationCodeCommand(Email), CancellationToken.None);

        Assert.Equal(ResendStatus.Accepted, result.Status);
        Assert.Single(_codes.Codes);
        Assert.Equal(VerificationCodeStatus.Active, existing.Status);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ExecuteAsync_over_hourly_cap_returns_accepted_without_creating_or_sending_a_code()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        _users.Seed(user);

        for (var i = 0; i < AuthTestData.VerificationPolicy.MaxCodesPerHour; i++)
        {
            var code = AuthTestData.CreateCode(
                user.Id, _codeHasher.Hash($"11111{i}"), Now - TimeSpan.FromMinutes(10));
            code.Supersede();
            _codes.Seed(code);
        }

        var result = await CreateUseCase().ExecuteAsync(
            new ResendEmailValidationCodeCommand(Email), CancellationToken.None);

        Assert.Equal(ResendStatus.Accepted, result.Status);
        Assert.Equal(AuthTestData.VerificationPolicy.MaxCodesPerHour, _codes.Codes.Count);
        Assert.All(_codes.Codes, code => Assert.Equal(VerificationCodeStatus.Superseded, code.Status));
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ExecuteAsync_when_allowed_supersedes_the_old_code_and_sends_a_new_one()
    {
        var user = AuthTestData.CreateUser(Email, "hashed", Now);
        var existing = AuthTestData.CreateCode(
            user.Id, _codeHasher.Hash("111111"), Now - TimeSpan.FromMinutes(5));
        _users.Seed(user);
        _codes.Seed(existing);

        var result = await CreateUseCase().ExecuteAsync(
            new ResendEmailValidationCodeCommand("User@Example.COM"), CancellationToken.None);

        Assert.Equal(ResendStatus.Accepted, result.Status);

        Assert.Equal(VerificationCodeStatus.Superseded, existing.Status);

        var created = Assert.Single(_codes.Codes, code => code.Id != existing.Id);
        Assert.Equal(user.Id, created.UserId);
        Assert.Equal(_codeHasher.Hash("777777"), created.CodeHash);
        Assert.NotEqual("777777", created.CodeHash);
        Assert.Equal(VerificationCodeStatus.Active, created.Status);
        Assert.Equal(Now + AuthTestData.VerificationPolicy.CodeLifetime, created.ExpiresAt);

        var email = Assert.Single(_sender.Sent);
        Assert.Equal(Email, email.Email);
        Assert.Equal(AuthTestData.Name, email.Name);
        Assert.Equal("777777", email.Code);
        Assert.Equal(created.ExpiresAt, email.ExpiresAt);
    }

    [Fact]
    public async Task ExecuteAsync_with_invalid_email_returns_validation_error()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new ResendEmailValidationCodeCommand("not-an-email"), CancellationToken.None);

        Assert.Equal(ResendStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("email", errors.Fields.Keys);
        Assert.Empty(_codes.Codes);
        Assert.Empty(_sender.Sent);
        Assert.Equal(0, _unitOfWork.Executions);
    }
}
