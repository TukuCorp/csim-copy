namespace CarbonSim.Web.Contracts;

/// <summary>The confirmation word typed into the server page's reset box.</summary>
public sealed record ResetDatabaseRequest(string ConfirmWord);

/// <summary>The confirmation word typed into the server page's restart box.</summary>
public sealed record RestartServerRequest(string ConfirmWord);

/// <summary>What a reset kept: the backup file name and how many saved exercises went.</summary>
public sealed record ResetDatabaseResponse(string BackupFileName, int DeletedRuns);

/// <summary>Whether the host is stopping after the response is sent.</summary>
public sealed record RestartServerResponse(bool Stopping);
