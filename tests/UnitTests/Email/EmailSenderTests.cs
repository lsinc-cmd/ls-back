using System.Globalization;
using LsBack.Application.Auth.Abstractions;
using LsBack.Infrastructure.Client.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LsBack.UnitTests.Email;

public class EmailSenderTests
{
    private const string Email = "ana@example.com";
    private const string Name = "Ana";
    private const string Code = "123456";

    private static readonly DateTimeOffset ExpiresAt = new(2026, 12, 3, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DevelopmentEmailSender_returns_true_and_logs_one_information_message_with_the_code()
    {
        var logger = new CapturingLogger<DevelopmentEmailSender>();
        var sender = new DevelopmentEmailSender(logger);

        var sent = await sender.TrySendEmailVerificationCodeAsync(
            Email, Name, Code, ExpiresAt, CancellationToken.None);

        Assert.True(sent);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("DEVELOPMENT E-MAIL", entry.Message);
        Assert.Contains(Email, entry.Message);
        Assert.Contains(Code, entry.Message);
        Assert.Contains(ExpiresAt.ToString(CultureInfo.InvariantCulture), entry.Message);
    }

    [Fact]
    public async Task DevelopmentEmailSender_returns_true_even_when_cancellation_is_requested()
    {
        var logger = new CapturingLogger<DevelopmentEmailSender>();
        var sender = new DevelopmentEmailSender(logger);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var sent = await sender.TrySendEmailVerificationCodeAsync(
            Email, Name, Code, ExpiresAt, cancellation.Token);

        Assert.True(sent);
        Assert.Single(logger.Entries);
    }

    [Fact]
    public async Task NotConfiguredEmailSender_returns_false_and_logs_one_error()
    {
        var logger = new CapturingLogger<NotConfiguredEmailSender>();
        var sender = new NotConfiguredEmailSender(logger);

        var sent = await sender.TrySendEmailVerificationCodeAsync(
            Email, Name, Code, ExpiresAt, CancellationToken.None);

        Assert.False(sent);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains("not configured", entry.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(Email, entry.Message);
    }

    [Fact]
    public void AddEmailSender_registers_the_development_sender_as_a_singleton_in_development()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        var returned = services.AddEmailSender(new FakeHostEnvironment(Environments.Development));

        Assert.Same(services, returned);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        var sender = provider.GetRequiredService<IEmailSender>();
        Assert.IsType<DevelopmentEmailSender>(sender);
        Assert.Same(sender, provider.GetRequiredService<IEmailSender>());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void AddEmailSender_registers_the_not_configured_sender_as_a_singleton_outside_development(string environmentName)
    {
        var services = new ServiceCollection();
        services.AddLogging();

        var returned = services.AddEmailSender(new FakeHostEnvironment(environmentName));

        Assert.Same(services, returned);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        var sender = provider.GetRequiredService<IEmailSender>();
        Assert.IsType<NotConfiguredEmailSender>(sender);
        Assert.Same(sender, provider.GetRequiredService<IEmailSender>());
    }

    private sealed record CapturedEntry(LogLevel Level, string Message);

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<CapturedEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add(new CapturedEntry(logLevel, formatter(state, exception)));
        }
    }

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "LsBack.UnitTests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
