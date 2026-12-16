using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

[Collection("App language")]
public sealed class DisplayRateTests
{
    private static readonly DisplayRate Film = new(60000, 1001);
    private static readonly DisplayRate Sixty = new(60, 1);
    private static SavedDisplayMode Mode(DisplayRate? rate = null, int nominal = 60) =>
        new() { Width = 1920, Height = 1080, Frequency = nominal, ExactRate = rate };

    [Fact]
    public void One_legacy_integer_can_cover_two_distinct_real_rates()
    {
        var modes = DisplayTimings.Merge([new(1920, 1080, 60), new(1920, 1080, 60)],
            [new(1920, 1080, Film), new(1920, 1080, Sixty), new(1920, 1080, new(60000, 1000))]);
        Assert.Equal(2, modes.Length);
        Assert.Equal(Sixty, modes[0].ExactRate);
        Assert.Equal(Film, modes[1].ExactRate);
        Assert.Equal(60, modes[1].Frequency);
        Assert.NotEqual(modes[0].Key, modes[1].Key);
        Assert.False(DisplayRate.Matches(modes[0], 60, Film, accepted: true));
        Assert.False(DisplayRate.Matches(modes[1], 60, null, accepted: true));
        Assert.True(DisplayRate.Matches(modes[1], 59, new(5994, 100), accepted: false));
    }

    [Fact]
    public void Unknown_or_interpolated_timings_are_never_offered_as_precise_modes()
    {
        var modes = DisplayTimings.Merge([new(1920, 1080, 59), new(1920, 1080, 60)],
            [new(3840, 2160, Film), new(1920, 1080, new(60, 0)), new(1920, 1080, new(120000, 1001))]);
        Assert.Equal([60, 59], modes.Select(x => x.Frequency));
        Assert.All(modes, mode => Assert.Null(mode.ExactRate));
        Assert.Null(DisplayTimings.Offered(modes, Mode(Film), 1920, 1080));
        Assert.NotNull(DisplayTimings.Offered(modes, Mode(), 1920, 1080));
        Assert.False(GameDisplayMode.Valid(Mode(new(60, 0))));
        Assert.False(GameDisplayMode.Valid(Mode(Film, 120)));
        Assert.False(GameDisplayMode.Valid(Mode(new(uint.MaxValue, 1))));
    }

    [Fact]
    public void Frequency_only_request_must_match_the_current_resolution()
    {
        var only = new SavedDisplayMode { Frequency = 59, ExactRate = Film };
        Assert.Null(DisplayTimings.Offered([Mode(Film)], only, 3840, 2160));
        Assert.Null(DisplayTimings.Offered([Mode(Sixty)], only, 1920, 1080));
        Assert.Equal(Film, DisplayTimings.Offered([Mode(Film)], only, 1920, 1080)?.ExactRate);
    }

    [Fact]
    public void Saved_keys_are_stable_across_language_and_json_round_trips()
    {
        var old = LocalizationService.Language;
        try
        {
            var mode = Mode(Film, 59);
            LocalizationService.SetLanguage("pl-PL");
            Assert.Equal("59,94", mode.RateText);
            var key = mode.Key;
            var saved = JsonSerializer.Serialize(mode);
            LocalizationService.SetLanguage("en-US");
            var restored = JsonSerializer.Deserialize<SavedDisplayMode>(saved)!;
            Assert.Equal(key, restored.Key);
            Assert.Equal("59.94", restored.RateText);
            Assert.Equal("1920x1080@60", Mode().Key);
            Assert.DoesNotContain("ExactRate", JsonSerializer.Serialize(Mode()));
        }
        finally { LocalizationService.SetLanguage(old); }
    }

    [Fact]
    public void Opening_a_live_picker_keeps_the_legacy_choice_until_the_user_picks_a_timing()
    {
        var current = new DisplayModeOption { Key = "current", UseCurrent = true };
        var legacy = new DisplayModeOption { Width = 1920, Height = 1080, Frequency = 60, Key = Mode().Key };
        var choices = DisplayModeOptions.Live([current, legacy], legacy, [Mode(Sixty), Mode(Film)]);
        Assert.Same(current, choices[0]);
        Assert.Same(legacy, choices[^1]);
        Assert.Equal("SavedModeSuffix", legacy.TextKey);
        Assert.Equal(Film, choices[2].ExactRate);
        var selected = choices[2];
        var again = DisplayModeOptions.Live(choices, selected, [Mode(Sixty), Mode(Film)]);
        Assert.Same(selected, again[2]);
        Assert.Equal(3, again.Count);
        Assert.Same(again, DisplayModeOptions.Live(again, selected, []));
    }

    [Fact]
    public void Restore_follows_a_renumbered_device_and_checks_the_physical_rate()
    {
        var entry = new LayoutEntry("A", "desk", "", 32, 1920, 1080, 60, 0, 0) { ExactRate = Film };
        var saved = DisplayIdentity.ParseLayout(DisplayIdentity.FormatLayout([entry]).Split("\r\n"));
        var context = new MonitorRestoreContext { OriginalPrimary = "A" };
        DisplayRestorePlan Check(DisplayRate? rate) => DisplayRestorePlan.Create(saved, context, [new MonitorInfo
        {
            Name = "D", MonitorId = "desk", IsPrimary = true, IsActive = true,
            ActiveLayout = entry with { Name = "D", ExactRate = rate }
        }]);
        Assert.True(Check(Film).Complete);
        Assert.False(Check(null).Complete);
        var wrong = Check(Sixty);
        Assert.False(wrong.Complete);
        Assert.Equal(Film, wrong.WrongRates["desk"].ExactRate);
        Assert.Empty(wrong.WrongModes);
        saved["A"].Remove("RateDenominator");
        Assert.False(DesktopSnapshot.CanRestore(saved));
        saved["A"]["RateDenominator"] = "0";
        Assert.False(DesktopSnapshot.CanRestore(saved));
        saved["A"]["RateDenominator"] = "500";
        Assert.False(DesktopSnapshot.CanRestore(saved));
        saved["A"].Remove("RateNumerator");
        saved["A"].Remove("RateDenominator");
        Assert.True(Check(null).Complete);
    }

    [Fact]
    public void Trial_refuses_a_driver_substitution_even_when_the_nominal_integer_matches()
    {
        var before = new DisplayReading("desk", "device", Mode(Film), null, new() { Width = 1920, Height = 1080 });
        var trial = DisplayTrial.Plan(before, Mode(Sixty), null);
        Assert.NotNull(trial.ProposedMode);
        Assert.False(trial.Verified(before));
        Assert.True(trial.Verified(before with { Mode = Mode(Sixty) }));
        Assert.False(trial.Verified(before with { Mode = Mode() }));
    }
}
