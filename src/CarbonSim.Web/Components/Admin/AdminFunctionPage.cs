using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Shared;
using Microsoft.AspNetCore.Components;

namespace CarbonSim.Web.Components.Admin;

/// <summary>
/// What every function page of the console adds: the session, and the way a control reports back
/// beside its own form.
/// </summary>
public abstract class AdminFunctionPage : AdminRunPage
{
    [Inject] protected AdminContext Context { get; set; } = null!;

    /// <summary>A form opens on its first choice, so the trainer is never looking at a blank box wondering whether it worked.</summary>
    protected static int Selected(int chosen, IEnumerable<int> available) =>
        available.Contains(chosen) ? chosen : available.First();

    protected static string UnitName(AdminRunDetail run, int unitId) =>
        run.Units.FirstOrDefault(unit => unit.Id == unitId)?.Label ?? string.Empty;

    /// <summary>
    /// Runs a control and reports what happened where it happened: the console's own notice band
    /// sits at the top of the page, which is out of sight from a form halfway down it, and a
    /// refused action used to leave the trainer nothing to read at all.
    /// </summary>
    protected async Task ActAsync(Func<IAdminSession, Task> action, string success, Action<ConsoleNotice?> report)
    {
        ArgumentNullException.ThrowIfNull(report);

        report(null);
        await Context.ActAsync(action, success);

        report(Context.Snapshot.Error is { } error
            ? new ConsoleNotice(error, IsError: true)
            : new ConsoleNotice(success, IsError: false));
    }
}
