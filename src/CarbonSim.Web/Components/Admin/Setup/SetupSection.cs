using CarbonSim.Web.Admin;
using Microsoft.AspNetCore.Components;

namespace CarbonSim.Web.Components.Admin.Setup;

/// <summary>
/// One card of the setup screen. All cards edit the same draft, and a component redraws only itself
/// after an event, so every edit is passed up for the page to redraw the cards that show it too.
/// </summary>
public abstract class SetupSection : ComponentBase, IHandleEvent
{
    private ScenarioDraft? _shown;

    [Parameter, EditorRequired] public ScenarioDraft Draft { get; set; } = null!;

    [Parameter, EditorRequired] public EventCallback Changed { get; set; }

    async Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem item, object? arg)
    {
        await item.InvokeAsync(arg);
        await Changed.InvokeAsync();
    }

    protected override void OnParametersSet()
    {
        if (!ReferenceEquals(_shown, Draft))
        {
            _shown = Draft;
            OnDraftOpened();
        }
    }

    /// <summary>Another draft is on the screen: what was picked or typed for the last one does not carry over.</summary>
    protected virtual void OnDraftOpened()
    {
    }
}
