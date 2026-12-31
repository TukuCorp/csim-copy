namespace CarbonSim.Web.Components.Shared;

/// <summary>What a form has to say for itself after its button was pressed.</summary>
public sealed record ConsoleNotice(string Text, bool IsError);
