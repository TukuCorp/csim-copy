using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Components.Admin;

/// <summary>
/// What every function page of the console shares: the run it was opened on, the session, and the
/// way a control reports back beside its own form.
/// </summary>
public abstract class AdminFunctionPage : ComponentBase
{
    [Parameter] public Guid SimulationId { get; set; }

    [CascadingParameter] protected AdminSnapshot? Snapshot { get; set; }

    [Inject] protected IStringLocalizer<SharedStrings> Strings { get; set; } = null!;

    [Inject] protected AdminContext Context { get; set; } = null!;

    protected AdminRunDetail? Run => Snapshot?.RunId == SimulationId ? Snapshot?.Run : null;

    /// <summary>The run's currency, which every amount on the page is written and typed in.</summary>
    protected CurrencyDisplay Currency => Run?.Currency ?? Display.Currency;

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

    /// <summary>What a console form has to say for itself.</summary>
    protected sealed record ConsoleNotice(string Text, bool IsError);
}
