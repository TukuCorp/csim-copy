namespace CarbonSim.Web;

/// <summary>
/// The host's own settings, bound from the "CarbonSim" configuration section and read once at
/// start-up: where the database and the scenario live, which PIN gates registration, and how a
/// password-reset code reaches the person who asked for it. Nothing here is a secret in the source
/// tree; a deployment supplies the PIN through its own configuration.
/// </summary>
public sealed class CarbonSimHostOptions
{
    /// <summary>The configuration section these settings are bound from.</summary>
    public const string SectionName = "CarbonSim";

    /// <summary>Writes every message to the log at warning level because no transport is configured.</summary>
    public const string LogEmailSender = "Log";

    /// <summary>Keeps sent messages in memory; the development host and the tests use this.</summary>
    public const string InMemoryEmailSender = "InMemory";

    /// <summary>Applies the data project's migrations; what a host that keeps its data does.</summary>
    public const string MigrateSchema = "Migrate";

    /// <summary>Builds the schema from the model and keeps no migration history.</summary>
    public const string SchemaFromModel = "FromModel";

    /// <summary>The application database. SQLite, by default a file next to the host.</summary>
    public string ConnectionString { get; set; } = "Data Source=carbonsim.sqlite";

    /// <summary>
    /// Which database engine <see cref="ConnectionString"/> opens: <c>Sqlite</c> (the default, a
    /// file next to the host) or <c>Postgres</c> (a server). The engine is persistence-neutral, so
    /// this and the connection string are the whole of the choice. PostgreSQL is built from the
    /// model rather than the SQLite migration set, which the deployment notes explain.
    /// </summary>
    public string Provider { get; set; } = CarbonSim.Data.DatabaseProviders.Sqlite;

    /// <summary>
    /// The administrator access PIN a visitor must quote to register. Empty closes registration,
    /// so a deployment that forgets to configure a PIN cannot be registered against.
    /// </summary>
    public string RegistrationPin { get; set; } = string.Empty;

    /// <summary>
    /// The scenario whose human companies can be claimed: absolute, or relative to the content root
    /// and then to the app's own folder, which carries the shipped scenarios (see
    /// <see cref="ScenarioPath"/>).
    /// </summary>
    public string ScenarioFile { get; set; } = "scenarios/vietnam-2024.json";

    /// <summary>
    /// Where <see cref="ScenarioFile"/> points. A relative path is tried against the content root
    /// first, so an operator's own file beside appsettings wins, and then against the app's base
    /// folder, where the build copies the shipped scenarios - which is what makes `dotnet run` from
    /// the source tree and a published folder started from anywhere both find the same file.
    /// </summary>
    public string ScenarioPath(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        if (Path.IsPathRooted(ScenarioFile))
        {
            return ScenarioFile;
        }

        string underContentRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, ScenarioFile));
        string underApp = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ScenarioFile));

        return File.Exists(underContentRoot) || !File.Exists(underApp) ? underContentRoot : underApp;
    }

    /// <summary>
    /// Development only: starts the configured scenario as a live run at boot so `dotnet run` shows
    /// a game without an administrator console. The shipped configuration leaves it off.
    /// </summary>
    public bool StartDemoSimulation { get; set; }

    /// <summary>
    /// How the host brings the database schema up: <see cref="MigrateSchema"/> (the default) applies
    /// the migrations the data project ships, while <see cref="SchemaFromModel"/> builds the schema
    /// from the model and keeps no history. A throwaway host - an integration test run, a demo box -
    /// uses the second, because it drops its database anyway and must not depend on the migrations
    /// being regenerated in step with the model.
    /// </summary>
    public string Schema { get; set; } = MigrateSchema;

    /// <summary>
    /// How reset codes are delivered: <see cref="LogEmailSender"/> or
    /// <see cref="InMemoryEmailSender"/>. Any other value stops the host at start-up rather than
    /// quietly dropping mail.
    /// </summary>
    public string EmailSender { get; set; } = LogEmailSender;

    /// <summary>How long an emailed reset code stays usable, in minutes.</summary>
    public int ResetCodeLifetimeMinutes { get; set; } = 15;

    /// <summary>How many wrong codes an open reset accepts before the host closes it.</summary>
    public int ResetCodeMaxAttempts { get; set; } = 5;

    /// <summary>
    /// The address of the exercise administrator the host creates for itself at boot, or empty to
    /// create none. A deployment supplies it so there is a way into the console without a second
    /// tool; development sets one so `dotnet run` can be driven end to end.
    /// </summary>
    public string AdminEmail { get; set; } = string.Empty;

    /// <summary>The password for <see cref="AdminEmail"/>; empty disables the bootstrap account.</summary>
    public string AdminPassword { get; set; } = string.Empty;

    /// <summary>
    /// The currency the screens show money in: <see cref="CurrencyDisplay.Usd"/> (the engine's own
    /// unit, which the trainer deck quotes) or <see cref="CurrencyDisplay.Vnd"/>, converted at
    /// <see cref="VndPerUsd"/>. The engine never sees a second currency.
    /// </summary>
    public string DisplayCurrency { get; set; } = CurrencyDisplay.Usd;

    /// <summary>How many dong one internal (US dollar) unit is worth when the display is VND.</summary>
    public decimal VndPerUsd { get; set; } = CurrencyDisplay.DefaultVndPerUsd;

    /// <summary>
    /// Where the trainer's translation overrides live: a JSON file of the shape
    /// <c>{"en": {"Key": "value"}, "vi": {...}}</c>. Empty keeps the default,
    /// <c>App_Data/translation-overrides.json</c> under the content root.
    /// </summary>
    public string TranslationOverridesFile { get; set; } = string.Empty;

    /// <summary>
    /// Where the currencies the setup screen offers live: a JSON list of code, sign and decimals.
    /// Empty keeps the default, <c>App_Data/currencies.json</c> under the content root.
    /// </summary>
    public string CurrenciesFile { get; set; } = string.Empty;

    /// <summary>
    /// Where the glossary a trainer uploads lives: JSON of each language's terms and definitions.
    /// Empty keeps the default, <c>App_Data/glossary.json</c> under the content root, and with no
    /// file the player glossary reads the shipped resources.
    /// </summary>
    public string GlossaryFile { get; set; } = string.Empty;
}
