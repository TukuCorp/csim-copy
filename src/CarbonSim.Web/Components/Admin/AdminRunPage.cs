using CarbonSim.Web.Admin;
using CarbonSim.Web.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Components.Admin;

/// <summary>What every console page about one run shares: the run it was opened on.</summary>
public abstract class AdminRunPage : ComponentBase
{
    [Parameter] public Guid SimulationId { get; set; }

    [CascadingParameter] protected AdminSnapshot? Snapshot { get; set; }

    [Inject] protected IStringLocalizer<SharedStrings> Strings { get; set; } = null!;

    protected AdminRunDetail? Run => Snapshot?.RunId == SimulationId ? Snapshot?.Run : null;
}
