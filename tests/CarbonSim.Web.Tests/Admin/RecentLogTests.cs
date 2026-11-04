using CarbonSim.Web.Accounts;
using CarbonSim.Web.Admin;
using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// The host's own short memory of what it logged, which the server page shows an administrator.
/// What it keeps is a copy for reading on a screen, so anything a secret could ride on is taken
/// out before it is kept: mail written to the log, configured secret values, exception text.
/// </summary>
public sealed class RecentLogTests
{
    private const string Category = "CarbonSim.Web.Tests.Somewhere";

    [Fact]
    public void Keeps_the_newest_lines_first_and_only_as_many_as_it_holds()
    {
        using RecentLog log = new(capacity: 3, secrets: []);
        ILogger logger = log.CreateLogger(Category);

        for (int line = 1; line <= 5; line++)
        {
            logger.LogInformation("Line {Number}", line);
        }

        log.Lines.Select(line => line.Text).Should().Equal("Line 5", "Line 4", "Line 3");
        log.Lines.Should().OnlyContain(line => line.Level == LogLevel.Information && line.Category == Category);
    }

    [Fact]
    public void Ignores_debug_and_trace_chatter()
    {
        using RecentLog log = new(capacity: 10, secrets: []);
        ILogger logger = log.CreateLogger(Category);

        logger.LogTrace("trace");
        logger.LogDebug("debug");
        logger.LogWarning("warning");

        log.Lines.Select(line => line.Text).Should().Equal("warning");
    }

    [Fact]
    public void Withholds_mail_the_host_wrote_to_its_log_because_it_carries_reset_codes()
    {
        using RecentLog log = new(capacity: 10, secrets: []);
        ILogger mail = log.CreateLogger(typeof(LoggingEmailSender).FullName!);

        mail.LogWarning("The message for {Recipient}:\n{Body}", "player@example.com", "Your reset code is 482913.");

        RecentLogLine line = log.Lines.Should().ContainSingle().Subject;
        line.Withheld.Should().BeTrue();
        line.Level.Should().Be(LogLevel.Warning);
        line.Text.Should().BeEmpty();
    }

    [Fact]
    public void Masks_every_configured_secret_value_wherever_it_appears()
    {
        using RecentLog log = new(capacity: 10, secrets: ["pin-7731", "s3cret-admin-pass", "", "   "]);
        ILogger logger = log.CreateLogger(Category);

        logger.LogWarning("Someone quoted pin-7731 and then s3cret-admin-pass, then pin-7731 again.");

        string text = log.Lines.Should().ContainSingle().Subject.Text;
        text.Should().NotContain("pin-7731").And.NotContain("s3cret-admin-pass");
        text.Should().Be($"Someone quoted {RecentLog.Mask} and then {RecentLog.Mask}, then {RecentLog.Mask} again.");
    }

    [Fact]
    public void Masks_a_secret_it_learns_after_start_up_and_still_masks_the_old_one()
    {
        using RecentLog log = new(capacity: 10, secrets: ["first-pin"]);
        ILogger logger = log.CreateLogger(Category);

        log.AddSecret("second-pin");
        log.AddSecret(" ");
        logger.LogWarning("Quoted first-pin and second-pin.");

        log.Lines.Should().ContainSingle().Which.Text.Should().Be($"Quoted {RecentLog.Mask} and {RecentLog.Mask}.");
    }

    [Fact]
    public void Masks_a_connection_string_and_the_password_inside_it()
    {
        const string connection = "Host=db.internal;Username=carbonsim;Password=hunter2-db;Database=carbonsim";

        using RecentLog log = new(capacity: 10, secrets: RecentLog.SecretsOf(connection));
        ILogger logger = log.CreateLogger(Category);

        logger.LogWarning("Could not open {Connection}", connection);
        logger.LogWarning("The password hunter2-db was refused.");

        log.Lines.Should().HaveCount(2);
        log.Lines.Should().OnlyContain(line => !line.Text.Contains("hunter2-db", StringComparison.Ordinal));
        log.Lines.Should().OnlyContain(line => !line.Text.Contains(connection, StringComparison.Ordinal));
    }

    [Fact]
    public void Names_an_exception_by_its_type_and_never_keeps_its_message()
    {
        using RecentLog log = new(capacity: 10, secrets: []);
        ILogger logger = log.CreateLogger(Category);

        logger.LogError(new InvalidOperationException("Data Source=/srv/secret.sqlite;Password=leak"), "A tick failed.");

        RecentLogLine line = log.Lines.Should().ContainSingle().Subject;
        line.Text.Should().Be("A tick failed.");
        line.Exception.Should().Be(nameof(InvalidOperationException));
        line.ToString().Should().NotContain("leak").And.NotContain("secret.sqlite");
    }
}
