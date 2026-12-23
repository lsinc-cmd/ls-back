using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace LsBack.FunctionalTests;

[Collection(AuthApiCollection.Name)]
public sealed class AuthFlowTests
{
    private const string Password = "CorrectHorseBattery1";

    private readonly AuthApiFactory _factory;

    public AuthFlowTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Register_returns_202_and_sends_one_code()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();

        var response = await RegisterAsync(client, email);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("{\"status\":\"EMAIL_VERIFICATION_REQUIRED\"}", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, _factory.Emails.CountFor(email));
        Assert.Matches("^[0-9]{6}$", _factory.Emails.LatestCodeFor(email)!);
    }

    [Fact]
    public async Task Duplicate_register_returns_202_without_a_new_code()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();

        var first = await RegisterAsync(client, email);
        var firstBody = await first.Content.ReadAsStringAsync();
        var second = await RegisterAsync(client, email);

        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Equal(firstBody, await second.Content.ReadAsStringAsync());
        Assert.Equal(1, _factory.Emails.CountFor(email));
    }

    [Fact]
    public async Task Validate_rejects_a_wrong_code_and_rejects_reuse_after_success()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();
        var code = await RegisterAndGetCodeAsync(client, email);
        var wrongCode = code == "000000" ? "000001" : "000000";

        var rejected = await client.PostAsJsonAsync("api/v1/auth/validate-email", new { email, code = wrongCode });

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("{\"status\":\"INVALID_CODE\"}", await rejected.Content.ReadAsStringAsync());

        var verified = await client.PostAsJsonAsync("api/v1/auth/validate-email", new { email, code });

        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        Assert.Equal("{\"status\":\"EMAIL_VERIFIED\"}", await verified.Content.ReadAsStringAsync());

        var reused = await client.PostAsJsonAsync("api/v1/auth/validate-email", new { email, code });

        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);
        Assert.Equal("{\"status\":\"INVALID_CODE\"}", await reused.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sign_in_before_verification_returns_403()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);

        var response = await client.PostAsJsonAsync("api/v1/auth/sign-in", new { email, password = Password });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("{\"status\":\"EMAIL_VERIFICATION_REQUIRED\"}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sign_in_after_verification_returns_tokens()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();
        await RegisterAndVerifyAsync(client, email);

        var response = await client.PostAsJsonAsync("api/v1/auth/sign-in", new { email, password = Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var rawBody = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(rawBody);
        var root = document.RootElement;

        Assert.True(root.TryGetProperty("accessToken", out _));
        Assert.True(root.TryGetProperty("refreshToken", out _));
        Assert.Equal("Bearer", root.GetProperty("tokenType").GetString());
        Assert.Equal(900, root.GetProperty("expiresIn").GetInt32());

        var tokens = await response.Content.ReadFromJsonAsync<TokenBody>();

        Assert.NotNull(tokens);
        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));
        Assert.Equal("Bearer", tokens.TokenType);
        Assert.Equal(900, tokens.ExpiresIn);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_return_the_same_401()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();
        await RegisterAndVerifyAsync(client, email);

        var wrongPassword = await client.PostAsJsonAsync("api/v1/auth/sign-in", new { email, password = "WrongPassword123" });
        var unknownEmail = await client.PostAsJsonAsync(
            "api/v1/auth/sign-in", new { email = UniqueEmail(), password = Password });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);

        var wrongPasswordBody = await wrongPassword.Content.ReadAsStringAsync();

        Assert.Equal("{\"status\":\"INVALID_CREDENTIALS\"}", wrongPasswordBody);
        Assert.Equal(wrongPasswordBody, await unknownEmail.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_rejects_the_old_one()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();
        await RegisterAndVerifyAsync(client, email);
        var signIn = await SignInAsync(client, email);

        var refresh = await client.PostAsJsonAsync(
            "api/v1/auth/refresh-token", new { refreshToken = signIn.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

        var rotated = await refresh.Content.ReadFromJsonAsync<TokenBody>();

        Assert.NotNull(rotated);
        Assert.NotEqual(signIn.RefreshToken, rotated.RefreshToken);
        Assert.False(string.IsNullOrWhiteSpace(rotated.AccessToken));
        Assert.Equal("Bearer", rotated.TokenType);

        var reused = await client.PostAsJsonAsync(
            "api/v1/auth/refresh-token", new { refreshToken = signIn.RefreshToken });

        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
        Assert.Equal("{\"status\":\"INVALID_REFRESH_TOKEN\"}", await reused.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Resend_is_silent_inside_the_cooldown_and_sends_a_new_code_afterwards()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);

        var insideCooldown = await client.PostAsJsonAsync(
            "api/v1/auth/resend-email-validation-code", new { email });

        Assert.Equal(HttpStatusCode.Accepted, insideCooldown.StatusCode);
        Assert.Equal("{\"status\":\"CODE_SENT\"}", await insideCooldown.Content.ReadAsStringAsync());
        Assert.Equal(1, _factory.Emails.CountFor(email));

        _factory.Time.Advance(TimeSpan.FromMilliseconds(1100));

        var afterCooldown = await client.PostAsJsonAsync(
            "api/v1/auth/resend-email-validation-code", new { email });

        Assert.Equal(HttpStatusCode.Accepted, afterCooldown.StatusCode);
        Assert.Equal(2, _factory.Emails.CountFor(email));
        Assert.Matches("^[0-9]{6}$", _factory.Emails.LatestCodeFor(email)!);
    }

    [Fact]
    public async Task Invalid_payloads_return_the_validation_envelope()
    {
        using var client = _factory.CreateClient();

        var register = await client.PostAsJsonAsync(
            "api/v1/auth/register", new { name = "", email = "not-an-email", password = "short" });

        await AssertValidationErrorsAsync(register, "name", "email", "password");

        var validate = await client.PostAsJsonAsync(
            "api/v1/auth/validate-email", new { email = "not-an-email", code = "123" });

        await AssertValidationErrorsAsync(validate, "email", "code");

        var refresh = await client.PostAsJsonAsync(
            "api/v1/auth/refresh-token", new { refreshToken = " " });

        await AssertValidationErrorsAsync(refresh, "refreshToken");

        var resend = await client.PostAsJsonAsync(
            "api/v1/auth/resend-email-validation-code", new { email = "not-an-email" });

        await AssertValidationErrorsAsync(resend, "email");

        var signIn = await client.PostAsJsonAsync(
            "api/v1/auth/sign-in", new { email = UniqueEmail(), password = "" });

        await AssertValidationErrorsAsync(signIn, "password");
    }

    [Fact]
    public async Task Register_rejects_oversized_name_and_email_with_validation_envelope()
    {
        using var client = _factory.CreateClient();
        var longName = new string('a', 201);
        var longEmail = new string('a', 64) + "@" + new string('b', 252) + ".com";

        Assert.Equal(321, longEmail.Length);

        var nameResponse = await client.PostAsJsonAsync(
            "api/v1/auth/register", new { name = longName, email = UniqueEmail(), password = Password });

        await AssertValidationErrorsAsync(nameResponse, "name");

        var emailResponse = await client.PostAsJsonAsync(
            "api/v1/auth/register", new { name = "Ada Lovelace", email = longEmail, password = Password });

        await AssertValidationErrorsAsync(emailResponse, "email");
    }

    [Fact]
    public async Task Passwords_are_measured_in_utf8_bytes()
    {
        using var client = _factory.CreateClient();
        var password = string.Concat(Enumerable.Repeat("😀", 25));

        var register = await client.PostAsJsonAsync(
            "api/v1/auth/register", new { name = "Ada Lovelace", email = UniqueEmail(), password });

        await AssertValidationErrorsAsync(register, "password");

        var signIn = await client.PostAsJsonAsync(
            "api/v1/auth/sign-in", new { email = UniqueEmail(), password });

        await AssertValidationErrorsAsync(signIn, "password");
    }

    [Fact]
    public async Task Malformed_or_missing_bodies_return_the_invalid_request_envelope()
    {
        using var client = _factory.CreateClient();

        var malformed = await client.PostAsync(
            "api/v1/auth/register", new StringContent("{", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("{\"status\":\"INVALID_REQUEST\"}", await malformed.Content.ReadAsStringAsync());

        var missing = await client.PostAsync(
            "api/v1/auth/register", new StringContent(string.Empty, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("{\"status\":\"INVALID_REQUEST\"}", await missing.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unsupported_content_type_returns_415_with_the_invalid_request_envelope()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsync(
            "api/v1/auth/register", new StringContent("{}", Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal("{\"status\":\"INVALID_REQUEST\"}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Resend_for_a_verified_account_returns_202_without_a_new_code()
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();
        await RegisterAndVerifyAsync(client, email);

        var response = await client.PostAsJsonAsync(
            "api/v1/auth/resend-email-validation-code", new { email });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("{\"status\":\"CODE_SENT\"}", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, _factory.Emails.CountFor(email));
    }

    [Fact]
    public async Task Validate_for_an_unknown_account_returns_invalid_code()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "api/v1/auth/validate-email", new { email = UniqueEmail(), code = "123456" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("{\"status\":\"INVALID_CODE\"}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Resend_is_rate_limited_per_remote_ip()
    {
        using var factory = _factory.WithWebHostBuilder(_ => { });
        using var client = factory.CreateClient();

        for (var attempt = 0; attempt < 10; attempt++)
        {
            var response = await client.PostAsJsonAsync(
                "api/v1/auth/resend-email-validation-code", new { email = UniqueEmail() });

            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        var limited = await client.PostAsJsonAsync(
            "api/v1/auth/resend-email-validation-code", new { email = UniqueEmail() });

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("{\"status\":\"TOO_MANY_REQUESTS\"}", await limited.Content.ReadAsStringAsync());
        Assert.NotNull(limited.Headers.RetryAfter);

        var register = await client.PostAsJsonAsync(
            "api/v1/auth/register", new { name = "Ada Lovelace", email = UniqueEmail(), password = Password });

        Assert.Equal(HttpStatusCode.Accepted, register.StatusCode);

        var signIn = await client.PostAsJsonAsync(
            "api/v1/auth/sign-in", new { email = UniqueEmail(), password = Password });

        Assert.Equal(HttpStatusCode.Unauthorized, signIn.StatusCode);
    }

    private async Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email)
    {
        return await client.PostAsJsonAsync("api/v1/auth/register", new { name = "Ada Lovelace", email, password = Password });
    }

    private async Task<string> RegisterAndGetCodeAsync(HttpClient client, string email)
    {
        var response = await RegisterAsync(client, email);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        return _factory.Emails.LatestCodeFor(email)
            ?? throw new InvalidOperationException("No verification code was captured.");
    }

    private async Task RegisterAndVerifyAsync(HttpClient client, string email)
    {
        var code = await RegisterAndGetCodeAsync(client, email);

        var response = await client.PostAsJsonAsync("api/v1/auth/validate-email", new { email, code });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<TokenBody> SignInAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("api/v1/auth/sign-in", new { email, password = Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tokens = await response.Content.ReadFromJsonAsync<TokenBody>();

        return tokens ?? throw new InvalidOperationException("The token body was empty.");
    }

    private static async Task AssertValidationErrorsAsync(
        HttpResponseMessage response, params string[] expectedFields)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ErrorBody>();

        Assert.NotNull(body);
        Assert.Equal("VALIDATION_ERROR", body.Status);
        Assert.NotNull(body.Errors);
        Assert.Equal(expectedFields.Order(), body.Errors.Keys.Order());
    }

    private static string UniqueEmail()
    {
        return $"user-{Guid.NewGuid():N}@example.test";
    }

    private sealed record TokenBody(string AccessToken, string RefreshToken, string TokenType, int ExpiresIn);

    private sealed record ErrorBody(string Status, Dictionary<string, string[]>? Errors);
}
