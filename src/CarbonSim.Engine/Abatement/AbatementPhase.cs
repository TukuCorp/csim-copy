namespace CarbonSim.Engine.Abatement;

/// <summary>A stretch of a project's life, in points of the run: year Y runs from Y to Y + 1.</summary>
public sealed record AbatementPhase(AbatementStatus Status, decimal From, decimal To);
