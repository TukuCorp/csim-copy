using CarbonSim.Web.Player;
using CarbonSim.Web.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Components.Pages;

/// <summary>What every player screen of a run shares: the picture the layout keeps current for it.</summary>
public abstract class PlayerPage : ComponentBase
{
    [CascadingParameter] protected PlayerScreenSnapshot? Screen { get; set; }

    [Parameter] public Guid SimulationId { get; set; }

    [Inject] protected IStringLocalizer<SharedStrings> Strings { get; set; } = null!;

    protected PlayerView? View => Screen?.View;
}
