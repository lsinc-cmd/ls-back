using LsBack.Application.Auth.Models;
using LsBack.Application.Auth.UseCases;
using LsBack.UnitTests.Auth.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace LsBack.UnitTests.Auth;

public class RegisterUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeUserRepository _users = new();
    private readonly FakeEmailVerificationCodeRepository _codes = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakePasswordHasher _passwords = new();
    private readonly FakeVerificationCodeGenerator _codeGenerator = new("654321");
    private readonly FakeVerificationCodeHasher _codeHasher = new();
    private readonly FakeEmailSender _sender = new();
    private readonly FakeTimeProvider _time = new(Now);

    private RegisterUseCase CreateUseCase()
    {
        return new RegisterUseCase(
            _users,
            _codes,
            _unitOfWork,
            _passwords,
            _codeGenerator,
            _codeHasher,
            _sender,
            _time,
            AuthTestData.VerificationPolicy);
    }

    [Fact]
    public async Task ExecuteAsync_with_valid_input_creates_pending_user_and_active_hashed_code()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new RegisterCommand(" Ana ", "User@Example.COM", AuthTestData.Password),
            CancellationToken.None);

        Assert.Equal(RegisterStatus.Accepted, result.Status);

        var user = Assert.Single(_users.Users);
        Assert.Equal("Ana", user.Name);
        Assert.Equal("user@example.com", user.Email);
        Assert.Equal(_passwords.Hash(AuthTestData.Password), user.PasswordHash);
        Assert.Null(user.EmailVerifiedAt);

        var code = Assert.Single(_codes.Codes);
        Assert.Equal(user.Id, code.UserId);
        Assert.Equal(_codeHasher.Hash("654321"), code.CodeHash);
        Assert.NotEqual("654321", code.CodeHash);
        Assert.True(code.IsActive(Now));
        Assert.Equal(Now + AuthTestData.VerificationPolicy.CodeLifetime, code.ExpiresAt);
        Assert.Equal(1, _unitOfWork.Executions);

        var email = Assert.Single(_sender.Sent);
        Assert.Equal("user@example.com", email.Email);
        Assert.Equal("Ana", email.Name);
        Assert.Equal("654321", email.Code);
        Assert.Equal(code.ExpiresAt, email.ExpiresAt);
    }

    [Theory]
    [InlineData(" ", "user@example.com", AuthTestData.Password, "name")]
    [InlineData("Ana", "not-an-email", AuthTestData.Password, "email")]
    [InlineData("Ana", "user@example.com", "short", "password")]
    [InlineData(
        "Ana",
        "user@example.com",
        "0123456789012345678901234567890123456789012345678901234567890123456789012",
        "password")]
    public async Task ExecuteAsync_with_invalid_input_returns_validation_error_without_persisting(
        string name, string email, string password, string key)
    {
        var result = await CreateUseCase().ExecuteAsync(
            new RegisterCommand(name, email, password), CancellationToken.None);

        Assert.Equal(RegisterStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains(key, errors.Fields.Keys);

        Assert.Empty(_users.Users);
        Assert.Empty(_codes.Codes);
        Assert.Empty(_sender.Sent);
        Assert.Equal(0, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_201_character_name_returns_validation_error_without_persisting()
    {
        var result = await CreateUseCase().ExecuteAsync(
            new RegisterCommand(new string('a', 201), "user@example.com", AuthTestData.Password),
            CancellationToken.None);

        Assert.Equal(RegisterStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("name", errors.Fields.Keys);
        Assert.Empty(_users.Users);
        Assert.Empty(_codes.Codes);
        Assert.Empty(_sender.Sent);
        Assert.Equal(0, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_321_character_email_returns_validation_error_without_persisting()
    {
        var email = new string('a', 64) + "@" + new string('b', 252) + ".com";

        Assert.Equal(321, email.Length);

        var result = await CreateUseCase().ExecuteAsync(
            new RegisterCommand("Ana", email, AuthTestData.Password),
            CancellationToken.None);

        Assert.Equal(RegisterStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("email", errors.Fields.Keys);
        Assert.Empty(_users.Users);
        Assert.Empty(_codes.Codes);
        Assert.Empty(_sender.Sent);
        Assert.Equal(0, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_multibyte_password_over_72_bytes_returns_validation_error()
    {
        var password = string.Concat(Enumerable.Repeat("😀", 25));

        var result = await CreateUseCase().ExecuteAsync(
            new RegisterCommand("Ana", "user@example.com", password),
            CancellationToken.None);

        Assert.Equal(RegisterStatus.ValidationError, result.Status);

        var errors = Assert.IsType<ValidationErrors>(result.Errors);
        Assert.Contains("password", errors.Fields.Keys);
        Assert.Empty(_users.Users);
        Assert.Equal(0, _unitOfWork.Executions);
    }

    [Fact]
    public async Task ExecuteAsync_with_duplicate_email_returns_accepted_without_sending()
    {
        _users.Seed(AuthTestData.CreateUser("user@example.com", "hashed", Now));

        var result = await CreateUseCase().ExecuteAsync(
            new RegisterCommand("Ana", "user@example.com", AuthTestData.Password),
            CancellationToken.None);

        Assert.Equal(RegisterStatus.Accepted, result.Status);
        Assert.Single(_users.Users);
        Assert.Empty(_codes.Codes);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ExecuteAsync_when_unit_of_work_reports_duplicate_returns_accepted_without_sending()
    {
        _users.ThrowDuplicateOnAdd = true;

        var result = await CreateUseCase().ExecuteAsync(
            new RegisterCommand("Ana", "user@example.com", AuthTestData.Password),
            CancellationToken.None);

        Assert.Equal(RegisterStatus.Accepted, result.Status);
        Assert.Empty(_users.Users);
        Assert.Empty(_codes.Codes);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ExecuteAsync_when_sender_fails_still_returns_accepted()
    {
        _sender.Result = false;

        var result = await CreateUseCase().ExecuteAsync(
            new RegisterCommand("Ana", "user@example.com", AuthTestData.Password),
            CancellationToken.None);

        Assert.Equal(RegisterStatus.Accepted, result.Status);
        Assert.Single(_users.Users);
        Assert.Single(_sender.Sent);
    }

    [Fact]
    public async Task ExecuteAsync_hashes_password_before_opening_the_unit_of_work()
    {
        var executionsAtHash = -1;
        _passwords.OnHash = _ => executionsAtHash = _unitOfWork.Executions;

        await CreateUseCase().ExecuteAsync(
            new RegisterCommand("Ana", "user@example.com", AuthTestData.Password),
            CancellationToken.None);

        Assert.Equal(0, executionsAtHash);
    }
}
