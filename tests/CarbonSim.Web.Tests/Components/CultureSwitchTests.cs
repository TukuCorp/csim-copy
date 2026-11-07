using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Localization;
using CarbonSim.Web.Player;
using CarbonSim.Web.Resources;
using CarbonSim.Web.Tests;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Every player screen follows the culture cookie: rendered under a Vietnamese culture it reads
/// the Vietnamese values, and under an English culture the English ones.
/// </summary>
public sealed class PlayerCultureSwitchTests : ScreenTestContext
{
    public PlayerCultureSwitchTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    public static TheoryData<Type, string> Pages => new()
    {
        { typeof(Dashboard), "Dashboard" },
        { typeof(Abatement), "Abatement" },
        { typeof(Auction), "AllowanceAuction" },
        { typeof(Exchange), "ExchangeMarket" },
        { typeof(Leaderboard), "Leaderboard" },
        { typeof(Messages), "MessageLog" },
        { typeof(Otc), "OtcMarket" },
        { typeof(CompanyManagement), "CompanyManagement" },
        { typeof(SurrenderAndBanking), "SurrenderAndBanking" },
        { typeof(SystemInfo), "SystemInfo" },
        { typeof(UnitInformation), "UnitInformation" },
        { typeof(Waiting), "WaitingForSimulationToStart" },
        { typeof(Glossary), "Glossary" },
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public void Player_page_follows_the_culture(Type page, string key)
    {
        string markup;
        string vietnamese;
        string english;

        using (new CultureScope("vi-VN"))
        {
            vietnamese = Localizer(Services)[key];
            markup = RenderPlayer(page);
        }

        using (new CultureScope("en-US"))
        {
            english = Localizer(Services)[key];
        }

        markup.Should().Contain(vietnamese, $"{page.Name} reads {key} in Vietnamese under a Vietnamese culture");

        if (!string.Equals(english, vietnamese, StringComparison.Ordinal))
        {
            markup.Should().NotContain(english, $"{page.Name} must not fall back to English under a Vietnamese culture");
        }
    }

    private string RenderPlayer(Type page)
    {
        if (page == typeof(Waiting))
        {
            return RenderComponent<Waiting>().Markup;
        }

        if (page == typeof(Glossary))
        {
            return RenderComponent<Glossary>().Markup;
        }

        return page.Name switch
        {
            nameof(Dashboard) => RenderComponent<Dashboard>(Player).Markup,
            nameof(Abatement) => RenderComponent<Abatement>(Player).Markup,
            nameof(Auction) => RenderComponent<Auction>(Player).Markup,
            nameof(Exchange) => RenderComponent<Exchange>(Player).Markup,
            nameof(Leaderboard) => RenderComponent<Leaderboard>(Player).Markup,
            nameof(Messages) => RenderComponent<Messages>(Player).Markup,
            nameof(Otc) => RenderComponent<Otc>(Player).Markup,
            nameof(CompanyManagement) => RenderComponent<CompanyManagement>(Player).Markup,
            nameof(SurrenderAndBanking) => RenderComponent<SurrenderAndBanking>(Player).Markup,
            nameof(SystemInfo) => RenderComponent<SystemInfo>(Player).Markup,
            nameof(UnitInformation) => RenderComponent<UnitInformation>(Player).Markup,
            _ => throw new InvalidOperationException($"No render path for {page.Name}.")
        };
    }

    private void Player<T>(ComponentParameterCollectionBuilder<T> parameters)
        where T : ComponentBase
    {
        parameters.AddCascadingValue(Snapshot);
    }
}

/// <summary>
/// Every console screen follows the culture cookie, like the player screens do.
/// </summary>
public sealed class AdminCultureSwitchTests : I18nAdminContext
{
    public AdminCultureSwitchTests()
        : base(
            Guid.Parse("5c1d2e3f-4a5b-4c6d-8e7f-9a0b1c2d3e4f"),
            new TranslationOverrideService(
                new TestHostEnvironment(Path.GetTempPath()),
                new CarbonSim.Web.CarbonSimHostOptions
                {
                    TranslationOverridesFile = Path.Combine(
                        Path.GetTempPath(),
                        "carbonsim-i18n-tests",
                        $"culture-{Guid.NewGuid():N}.json")
                }))
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = new CarbonSim.Web.Admin.ScenarioDraft
        {
            Name = "Draft run",
            Parameters = new CarbonSim.Web.Admin.DraftParameters
            {
                Years = 3,
                AuctionsPerYear = 4,
                YearLengthMinutes = 20m,
                AuctionDurationMinutes = 3m,
            },
        };
    }

    public static TheoryData<Type, string> Pages => new()
    {
        { typeof(AdminRun), "AdminRunControls" },
        { typeof(AdminMessages), "AdminAnnouncement" },
        { typeof(AdminFines), "AdminIssueFine" },
        { typeof(AdminOffsets), "AdminDisburseOffsets" },
        { typeof(AdminAbatement), "AdminAddAbatement" },
        { typeof(AdminShocks), "AdminShock" },
        { typeof(AdminModifications), "SystemModifications" },
        { typeof(AdminAutoTrade), "AdminAutomaticTrading" },
        { typeof(AdminMarkets), "LiveMarkets" },
        { typeof(AdminReports), "AdminReports" },
        { typeof(AdminSurrender), "AdminSurrenderStatus" },
        { typeof(AdminRuns), "AdminRuns" },
        { typeof(AdminSetup), "AdminSetup" },
        { typeof(AdminTranslations), "TranslationsHint" },
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public void Console_page_follows_the_culture(Type page, string key)
    {
        string markup;
        string vietnamese;
        string english;

        string viTitle = string.Empty;
        string enTitle = string.Empty;
        IRenderedFragment? fragment = null;

        using (new CultureScope("vi-VN"))
        {
            vietnamese = Localizer(Services)[key];
            viTitle = Localizer(Services)["AdminTranslations"];
            fragment = RenderFragment(page);
            markup = fragment.Markup;
        }

        using (new CultureScope("en-US"))
        {
            english = Localizer(Services)[key];
            enTitle = Localizer(Services)["AdminTranslations"];
        }

        markup.Should().Contain(vietnamese, $"{page.Name} reads {key} in Vietnamese under a Vietnamese culture");

        if (!string.Equals(english, vietnamese, StringComparison.Ordinal))
        {
            if (page == typeof(AdminTranslations))
            {
                // The table lists every English value by design, so the no-fallback check
                // scopes to the heading: the chrome reads Vietnamese, the body shows both.
                fragment!.Find("h1").TextContent.Should().Be(viTitle).And.NotBe(enTitle);
            }
            else
            {
                markup.Should().NotContain(english, $"{page.Name} must not fall back to English under a Vietnamese culture");
            }
        }
    }

    private IRenderedFragment RenderFragment(Type page)
    {
        if (page == typeof(AdminRuns))
        {
            return RenderComponent<AdminRuns>(parameters => parameters.AddCascadingValue(Snapshot));
        }

        if (page == typeof(AdminSetup))
        {
            return RenderComponent<AdminSetup>();
        }

        if (page == typeof(AdminTranslations))
        {
            return RenderComponent<AdminTranslations>();
        }

        return page.Name switch
        {
            nameof(AdminRun) => RenderComponent<AdminRun>(WithRun),
            nameof(AdminMessages) => RenderComponent<AdminMessages>(WithRun),
            nameof(AdminFines) => RenderComponent<AdminFines>(WithRun),
            nameof(AdminOffsets) => RenderComponent<AdminOffsets>(WithRun),
            nameof(AdminAbatement) => RenderComponent<AdminAbatement>(WithRun),
            nameof(AdminShocks) => RenderComponent<AdminShocks>(WithRun),
            nameof(AdminModifications) => RenderComponent<AdminModifications>(WithRun),
            nameof(AdminAutoTrade) => RenderComponent<AdminAutoTrade>(WithRun),
            // AdminMarkets, AdminReports and AdminSurrender declare their own run parameter
            // rather than inheriting it: the cascading snapshot and the run id, set directly.
            nameof(AdminMarkets) => RenderComponent<AdminMarkets>(SoloMarket),
            nameof(AdminReports) => RenderComponent<AdminReports>(SoloReport),
            nameof(AdminSurrender) => RenderComponent<AdminSurrender>(SoloSurrender),
            _ => throw new InvalidOperationException($"No render path for {page.Name}.")
        };
    }

    private void SoloMarket(ComponentParameterCollectionBuilder<AdminMarkets> parameters) =>
        parameters.AddCascadingValue(Snapshot).Add(page => page.SimulationId, SimulationId);

    private void SoloReport(ComponentParameterCollectionBuilder<AdminReports> parameters) =>
        parameters.AddCascadingValue(Snapshot).Add(page => page.SimulationId, SimulationId);

    private void SoloSurrender(ComponentParameterCollectionBuilder<AdminSurrender> parameters) =>
        parameters.AddCascadingValue(Snapshot).Add(page => page.SimulationId, SimulationId);

    private void WithRun<T>(ComponentParameterCollectionBuilder<T> parameters)
        where T : AdminFunctionPage
    {
        parameters
            .AddCascadingValue(Snapshot)
            .Add(page => page.SimulationId, SimulationId);
    }
}

/// <summary>
/// An admin screen context that also carries the trainer's translation overrides. It repeats the
/// shared console fixture because that fixture seals the service collection in its constructor,
/// before a subclass could add the override store.
/// </summary>
public class I18nAdminContext : TestContext
{
    protected I18nAdminContext(Guid simulationId, TranslationOverrideService overrides)
    {
        SimulationId = simulationId;

        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddLocalization();
        Services.AddSingleton<IAdminSession>(Session);
        Services.AddSingleton<ICharts>(new RecordingCharts());
        Services.AddSingleton(new AdminContextOptions { RefreshInterval = null });
        Services.AddSingleton(overrides);
        Services.AddSingleton(new CarbonSim.Web.Localization.GlossaryService(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions
            {
                GlossaryFile = Path.Combine(Path.GetTempPath(), "carbonsim-i18n-tests", $"culture-glossary-{Guid.NewGuid():N}.json"),
            },
            overrides));
        Services.AddSingleton(new CarbonSim.Web.Currency.ExerciseCurrencyCatalog(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions
            {
                CurrenciesFile = Path.Combine(Path.GetTempPath(), "carbonsim-i18n-tests", $"culture-currencies-{Guid.NewGuid():N}.json"),
            }));
        Services.AddSingleton(provider =>
        {
            AdminContext context = new(provider.GetRequiredService<IAdminSession>());
            context.AttachAsync(SimulationId).GetAwaiter().GetResult();

            return context;
        });

        Renderer.SetRendererInfo(
            new Microsoft.AspNetCore.Components.RendererInfo("Server", isInteractive: true));
    }

    protected StubAdminSession Session { get; } = new();

    protected Guid SimulationId { get; }

    protected AdminSnapshot Snapshot
    {
        get => Session.Snapshot;
        set => Session.Snapshot = value;
    }
    protected static IStringLocalizer<SharedStrings> Localizer(IServiceProvider services) =>
        services.GetRequiredService<IStringLocalizer<SharedStrings>>();
}
