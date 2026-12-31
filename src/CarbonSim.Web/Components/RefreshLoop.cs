namespace CarbonSim.Web.Components;

/// <summary>The clock behind every screen that keeps itself current.</summary>
internal static class RefreshLoop
{
    /// <summary>
    /// Runs the refresh on every tick until the screen goes away. One failed read (a run removed under
    /// the screen, a database hiccup) must not freeze it for good: it is reported and the next tick
    /// tries again.
    /// </summary>
    public static async Task RunAsync(TimeSpan interval, Func<Task> refresh, Action<Exception> onFailure, CancellationToken cancellationToken)
    {
        try
        {
            using PeriodicTimer timer = new(interval);

            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    await refresh();
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    onFailure(exception);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The screen is going away.
        }
    }
}
