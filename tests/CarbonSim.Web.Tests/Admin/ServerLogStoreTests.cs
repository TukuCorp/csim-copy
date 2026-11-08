using CarbonSim.Web;
using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// The server page copy of the recent log lines, redacted for the screen.
/// </summary>
public sealed class ServerLogStoreTests
{
    private const string Category = "CarbonSim.Web.Tests.Somewhere";

    private const string MailCategory = "CarbonSim.Web.Accounts.LoggingEmailSender";

    [Fact]
    public void Keeps_the_lines_oldest_first_and_only_as_many_as_it_holds()
    {
        ServerLogStore store = new(capacity: 3, secrets: []);
        using ILoggerFactory factory = LoggerFor(store);
        ILogger logger = factory.CreateLogger(Category);

        for (int line = 1; line <= 5; line++)
        {
            logger.LogInformation("Line {Number}", line);
        }

        IReadOnlyList<string> lines = store.Recent();
        lines.Should().HaveCount(3);
        lines[0].Should().Contain("Line 3");
        lines[1].Should().Contain("Line 4");
        lines[2].Should().Contain("Line 5");
    }

    [Fact]
    public void Ignores_debug_and_trace_chatter()
    {
        ServerLogStore store = new(capacity: 10, secrets: []);
        using ILoggerFactory factory = LoggerFor(store);
        ILogger logger = factory.CreateLogger(Category);

        logger.LogTrace("trace");
        logger.LogDebug("debug");
        logger.LogWarning("warning");

        store.Recent().Should().ContainSingle().Which.Should().Contain("warning");
    }

    [Fact]
    public void Withholds_mail_the_host_wrote_to_its_log_because_it_carries_reset_codes()
    {
        ServerLogStore store = new(capacity: 10, secrets: []);
        using ILoggerFactory factory = LoggerFor(store);
        factory.CreateLogger(Category).LogInformation("Host is up.");
        factory.CreateLogger(MailCategory).LogWarning("Reset code 482913 sent.");

        IReadOnlyList<string> lines = store.Recent();
        lines.Should().ContainSingle().Which.Should().Contain("Host is up.");
        lines.Should().OnlyContain(line => !line.Contains("482913", StringComparison.Ordinal));
    }

    [Fact]
    public void Masks_every_configured_secret_value_wherever_it_appears()
    {
        ServerLogStore store = new(capacity: 10, secrets: ["pin-7731", "s3cret-admin-pass", "", "   "]);
        using ILoggerFactory factory = LoggerFor(store);
        ILogger logger = factory.CreateLogger(Category);

        logger.LogWarning("Someone quoted pin-7731 and then s3cret-admin-pass, then pin-7731 again.");

        string text = store.Recent().Should().ContainSingle().Subject;
        text.Should().NotContain("pin-7731").And.NotContain("s3cret-admin-pass");
        text.Should().Contain("Someone quoted " + ServerLogStore.Mask + " and then " + ServerLogStore.Mask + ", then " + ServerLogStore.Mask + " again.");
    }

    [Fact]
    public void Masks_a_connection_string_and_the_password_inside_it()
    {
        const string connection = "Host=db.internal;Username=carbonsim;Password=hunter2-db;Database=carbonsim";

        ServerLogStore store = new(capacity: 10, secrets: ServerLogStore.SecretsOf(connection));
        using ILoggerFactory factory = LoggerFor(store);
        ILogger logger = factory.CreateLogger(Category);

        logger.LogWarning("Could not open {Connection}", connection);
        logger.LogWarning("The password hunter2-db was refused.");

        IReadOnlyList<string> lines = store.Recent();
        lines.Should().HaveCount(2);
        lines.Should().OnlyContain(line => !line.Contains("hunter2-db", StringComparison.Ordinal));
        lines.Should().OnlyContain(line => !line.Contains(connection, StringComparison.Ordinal));
    }

    [Fact]
    public void Names_an_exception_by_its_type_and_never_keeps_its_message()
    {
        ServerLogStore store = new(capacity: 10, secrets: []);
        using ILoggerFactory factory = LoggerFor(store);
        ILogger logger = factory.CreateLogger(Category);

        logger.LogError(new InvalidOperationException("Data Source=/srv/secret.sqlite;Password=leak"), "A tick failed.");

        string line = store.Recent().Should().ContainSingle().Subject;
        line.Should().Contain("A tick failed.");
        line.Should().Contain("(" + nameof(InvalidOperationException) + ")");
        line.Should().NotContain("leak").And.NotContain("secret.sqlite");
    }

    [Fact]
    public void Masks_a_secret_it_learns_after_start_up_and_still_masks_the_old_one()
    {
        ServerLogStore store = new(capacity: 10, secrets: ["first-pin"]);
        using ILoggerFactory factory = LoggerFor(store);
        ILogger logger = factory.CreateLogger(Category);

        store.AddSecret("second-pin");
        store.AddSecret(" ");
        logger.LogWarning("Quoted first-pin and second-pin.");

        store.Recent().Should().ContainSingle().Which.Should().Contain("Quoted " + ServerLogStore.Mask + " and " + ServerLogStore.Mask + ".");
    }

    private static ILoggerFactory LoggerFor(ServerLogStore store)
    {
        return LoggerFactory.Create(builder => builder.AddProvider(store));
    }
}
