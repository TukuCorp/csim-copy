using CarbonSim.Web;
using CarbonSim.Web.Localization;
using FluentAssertions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace CarbonSim.Web.Tests;

/// <summary>
/// The host-level translation overrides: what the trainer saves is what the screens read, from a
/// JSON file in the app data folder, with no restart in between.
/// </summary>
public sealed class TranslationOverrideTests : IDisposable
{
    private readonly string _file = Path.Combine(
        Path.GetTempPath(),
        "carbonsim-i18n-tests",
        $"overrides-{Guid.NewGuid():N}.json");

    [Fact]
    public async Task Get_returns_null_when_no_override_exists()
    {
        TranslationOverrideService service = Service();

        service.Get("Dashboard", "vi").Should().BeNull();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Set_then_Get_round_trips_both_cultures()
    {
        TranslationOverrideService service = Service();

        await service.SetAsync("Dashboard", "vi", "Bảng tùy chỉnh");
        await service.SetAsync("Dashboard", "en", "Custom dashboard");

        service.Get("Dashboard", "vi").Should().Be("Bảng tùy chỉnh");
        service.Get("Dashboard", "en").Should().Be("Custom dashboard");
    }

    [Fact]
    public async Task Entries_lists_every_resource_key_with_both_languages()
    {
        TranslationOverrideService service = Service();

        IReadOnlyList<TranslationEntry> entries = service.Entries();

        entries.Should().NotBeEmpty();
        entries.Select(entry => entry.Key).Should().OnlyHaveUniqueItems();
        entries.Should().Contain(entry => entry.Key == "Dashboard" && entry.English.Length > 0 && entry.Vietnamese.Length > 0);
    }

    [Fact]
    public async Task Entries_reflects_saved_overrides()
    {
        TranslationOverrideService service = Service();

        await service.SetAsync("Dashboard", "vi", "Bảng tùy chỉnh");

        service.Entries().Should().ContainSingle(entry =>
            entry.Key == "Dashboard" && entry.OverrideVietnamese == "Bảng tùy chỉnh" && entry.OverrideEnglish == null);
    }

    [Fact]
    public async Task Clear_removes_the_override()
    {
        TranslationOverrideService service = Service();

        await service.SetAsync("Dashboard", "vi", "Bảng tùy chỉnh");
        await service.ClearAsync("Dashboard", "vi");

        service.Get("Dashboard", "vi").Should().BeNull();
    }

    [Fact]
    public async Task Empty_value_clears_the_override()
    {
        TranslationOverrideService service = Service();

        await service.SetAsync("Dashboard", "vi", "Bảng tùy chỉnh");
        await service.SetAsync("Dashboard", "vi", "  ");

        service.Get("Dashboard", "vi").Should().BeNull();
    }

    [Fact]
    public async Task Set_refuses_unknown_keys_and_cultures()
    {
        TranslationOverrideService service = Service();

        await Assert.ThrowsAsync<ArgumentException>(() => service.SetAsync("NoSuchKey", "vi", "x"));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SetAsync("Dashboard", "fr", "x"));
    }

    [Fact]
    public async Task An_external_file_change_is_picked_up_without_a_restart()
    {
        TranslationOverrideService service = Service();
        service.Get("Dashboard", "vi").Should().BeNull();

        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        await File.WriteAllTextAsync(_file, "{\"vi\": {\"Dashboard\": \"Bảng ngoài\"}}");

        service.Get("Dashboard", "vi").Should().Be("Bảng ngoài");
    }

    [Fact]
    public void The_default_file_lives_in_the_app_data_folder()
    {
        TranslationOverrideService service = new(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSimHostOptions());

        service.FilePath.Should().Be(Path.Combine(Path.GetTempPath(), "App_Data", "translation-overrides.json"));
    }

    private TranslationOverrideService Service() =>
        new(new TestHostEnvironment(Path.GetTempPath()), new CarbonSimHostOptions { TranslationOverridesFile = _file });

    public void Dispose()
    {
        if (File.Exists(_file))
        {
            File.Delete(_file);
        }
    }
}

/// <summary>A host environment pointed at a scratch folder, for file-backed services.</summary>
internal sealed class TestHostEnvironment(string contentRootPath) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = "Test";

    public string ApplicationName { get; set; } = "CarbonSim.Web.Tests";

    public string ContentRootPath { get; set; } = contentRootPath;

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
