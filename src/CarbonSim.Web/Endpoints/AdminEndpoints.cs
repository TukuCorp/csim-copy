using System.Text;
using CarbonSim.Data.Accounts;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Contracts;
using CarbonSim.Web.Infrastructure;
using Microsoft.Extensions.Hosting;

namespace CarbonSim.Web.Endpoints;

/// <summary>The administrator surface of the host: what only the person running the exercise may see.</summary>
internal static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints
            .MapGet("/api/admin/accounts", ListAccountsAsync)
            .RequireAuthorization(HostAuthorization.AdministratorPolicy);

        endpoints
            .MapGet("/api/admin/runs", ListRunsAsync)
            .RequireAuthorization(HostAuthorization.AdministratorPolicy);

        // One report per run as a file a spreadsheet can open. The report name is part of the
        // path, so a link is something a trainer can paste into a browser or a worksheet.
        endpoints
            .MapGet("/api/admin/runs/{simulationId:guid}/reports/{report}.csv", ReportAsync)
            .RequireAuthorization(HostAuthorization.AdministratorPolicy);

        // The trainer's own copy of the database (admin #25). SQLite's online copy, so a save in
        // flight cannot tear it; a server database is refused with a message rather than streamed.
        endpoints
            .MapGet("/api/admin/database", DownloadDatabaseAsync)
            .RequireAuthorization(HostAuthorization.AdministratorPolicy);
        // Resetting the database and restarting the host (admin #25): guarded words, admin only.
        // A reset keeps a consistent backup first and is refused while a live exercise is on the
        // shelf; a restart stops the host only after its response is sent.
        endpoints
            .MapPost("/api/admin/database/reset", ResetDatabaseAsync)
            .RequireAuthorization(HostAuthorization.AdministratorPolicy);

        endpoints
            .MapPost("/api/admin/server/restart", RestartServerAsync)
            .RequireAuthorization(HostAuthorization.AdministratorPolicy);
    }

    private static async Task<IResult> ListAccountsAsync(IAccountStore store, CancellationToken cancellationToken)
    {
        IReadOnlyList<PlayerAccount> accounts = await store.ListAsync(cancellationToken).ConfigureAwait(false);

        return Results.Ok(accounts.Select(AdminAccountResponse.From).ToArray());
    }

    private static async Task<IResult> ListRunsAsync(IAdminSession admin, CancellationToken cancellationToken)
    {
        AdminSnapshot snapshot = await admin.SnapshotAsync(null, cancellationToken: cancellationToken).ConfigureAwait(false);

        return snapshot.IsAdministrator
            ? Results.Ok(snapshot.Runs)
            : Results.Forbid();
    }

    private static async Task<IResult> ReportAsync(
        Guid simulationId,
        string report,
        IAdminSession admin,
        CancellationToken cancellationToken)
    {
        string? csv = await admin.CsvAsync(simulationId, report, cancellationToken).ConfigureAwait(false);

        if (csv is null)
        {
            return Results.NotFound(new ErrorResponse($"There is no '{report}' report for simulation {simulationId}."));
        }

        return Results.File(Encoding.UTF8.GetBytes(csv), "text/csv", $"{report}.csv");
    }

    private static async Task<IResult> DownloadDatabaseAsync(
        CarbonSimHostOptions options,
        CancellationToken cancellationToken)
    {
        if (DatabaseBackup.RefusalFor(options.Provider) is { } refusal)
        {
            return Results.BadRequest(new ErrorResponse(refusal));
        }

        string path = await DatabaseBackup.CopyAsync(options.ConnectionString, cancellationToken).ConfigureAwait(false);

        // Closing the stream deletes the copy, so a download leaves nothing behind on the box.
        FileStream copy = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.DeleteOnClose);

        return Results.File(copy, "application/vnd.sqlite3", $"carbonsim-{DateTime.UtcNow:yyyyMMdd-HHmmss}.sqlite");
    }

    private static async Task<IResult> ResetDatabaseAsync(
        ResetDatabaseRequest request,
        IAdminSession admin,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admin);

        try
        {
            ResetDatabaseResult result = await admin
                .ResetDatabaseAsync(request?.ConfirmWord ?? string.Empty, cancellationToken)
                .ConfigureAwait(false);

            return Results.Ok(new ResetDatabaseResponse(result.BackupFileName, result.DeletedRuns));
        }
        catch (AdminBusyException busy)
        {
            return Results.Conflict(new ErrorResponse(busy.Message));
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
        catch (InvalidOperationException refusal)
        {
            return Results.BadRequest(new ErrorResponse(refusal.Message));
        }
    }

    private static async Task<IResult> RestartServerAsync(
        HttpContext context,
        RestartServerRequest request,
        IAdminSession admin,
        IHostApplicationLifetime lifetime,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admin);
        ArgumentNullException.ThrowIfNull(lifetime);

        try
        {
            // The word is checked now, so a wrong one is refused with the response; the stop itself
            // runs after the response is sent, so the administrator reads the acknowledgement.
            await admin
                .RequestRestartAsync(request?.ConfirmWord ?? string.Empty, new DeferredStopLifetime(context, lifetime), cancellationToken)
                .ConfigureAwait(false);

            return Results.Ok(new RestartServerResponse(Stopping: true));
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
        catch (InvalidOperationException refusal)
        {
            return Results.BadRequest(new ErrorResponse(refusal.Message));
        }
    }

    /// <summary>
    /// A lifetime that stops the host after the response is sent: the restart acknowledgement has
    /// to reach the browser before the process goes away, or the administrator reads a dropped
    /// connection instead of an answer.
    /// </summary>
    private sealed class DeferredStopLifetime(HttpContext context, IHostApplicationLifetime inner) : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => inner.ApplicationStarted;

        public CancellationToken ApplicationStopping => inner.ApplicationStopping;

        public CancellationToken ApplicationStopped => inner.ApplicationStopped;

        public void StopApplication() => context.Response.OnCompleted(() =>
        {
            inner.StopApplication();

            return Task.CompletedTask;
        });
    }
}
