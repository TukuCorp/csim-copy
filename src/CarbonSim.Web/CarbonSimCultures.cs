namespace CarbonSim.Web;

/// <summary>
/// The languages the screens can speak. English is complete today; Vietnamese terminology arrives
/// with the Vietnam localisation, and an untranslated key falls back to the neutral resource.
/// </summary>
public static class CarbonSimCultures
{
    public const string Default = "en";

    public const string Vietnamese = "vi";

    public const string CookieName = "carbonsim.culture";

    /// <summary>
    /// The two languages the host ships with. A language the trainer adds (admin #39) lives in
    /// <see cref="Localization.ExerciseLanguages"/>, per host rather than here, so a box that added
    /// one does not change what every other host and every test sees.
    /// </summary>
    public static IReadOnlyList<string> Supported { get; } = [Default, Vietnamese];
}
