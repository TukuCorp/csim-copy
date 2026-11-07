using System.Net;
using System.Xml.Linq;
using CarbonSim.Web.Localization;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests;

/// <summary>
/// The culture cookie reaches every screen: the sign-in page reads Vietnamese under a Vietnamese
/// cookie, and a trainer override shows on the same host without a restart.
/// </summary>
public sealed class CultureCookieTests : IClassFixture<CultureCookieTests.OverrideHost>
{
    private readonly OverrideHost _host;

    public CultureCookieTests(OverrideHost host)
    {
        _host = host;
    }

    [Fact]
    public async Task The_sign_in_page_reads_English_without_a_culture_cookie()
    {
        using HttpClient client = _host.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/sign-in");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain(English("SignIn"));
    }

    [Fact]
    public async Task The_sign_in_page_reads_Vietnamese_under_a_Vietnamese_cookie()
    {
        string html = await SignInAsync("c=vi|uic=vi");

        html.Should().Contain(WebUtility.HtmlEncode(Vietnamese("ResetTitle")));
        html.Should().Contain("lang=\"vi\"");
    }

    [Fact]
    public async Task A_trainer_override_shows_without_a_restart()
    {
        using IServiceScope scope = _host.Services.CreateScope();
        TranslationOverrideService overrides = scope.ServiceProvider.GetRequiredService<TranslationOverrideService>();

        await overrides.SetAsync("SignIn", "vi", "Custom sign in");

        (await SignInAsync("c=vi|uic=vi")).Should().Contain("Custom sign in");

        await overrides.ClearAsync("SignIn", "vi");

        (await SignInAsync("c=vi|uic=vi")).Should().Contain(WebUtility.HtmlEncode(Vietnamese("SignIn")));
    }

    private async Task<string> SignInAsync(string cookie)
    {
        using HttpClient client = _host.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, "/sign-in");
        request.Headers.Add("Cookie", $"carbonsim.culture={cookie}");

        HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync();
    }

    private static string English(string key) => Read("SharedStrings.resx")[key];

    private static string Vietnamese(string key) => Read("SharedStrings.vi.resx")[key];

    private static Dictionary<string, string> Read(string fileName)
    {
        string path = Path.Combine(RepositoryRoot(), "src", "CarbonSim.Web", "Resources", fileName);
        XDocument document = XDocument.Load(path);

        return document.Root!
            .Elements("data")
            .ToDictionary(
                element => element.Attribute("name")!.Value,
                element => element.Element("value")?.Value ?? string.Empty);
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CarbonSim.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("The repository root could not be found from the test output folder.");
    }

    /// <summary>A host whose translation overrides live in a scratch file of their own.</summary>
    public sealed class OverrideHost : FakeRosterHost
    {
        private readonly string _overrides = Path.Combine(
            Path.GetTempPath(),
            "carbonsim-i18n-tests",
            $"cookie-{Guid.NewGuid():N}.json");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("CarbonSim:TranslationOverridesFile", _overrides);
        }
    }
}
