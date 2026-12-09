using NightPursuit.Render;
using NightPursuit.Render.Drawing;

namespace NightPursuit.Phone.Tests;

/// <summary>The phone's HTML buttons against each other, the screen edges and the HUD the canvas draws.</summary>
public class PhoneLayoutTests
{
    public static TheoryData<double, double> Sizes => new()
    {
        { 956, 440 },   // the owner's iPhone 18 Pro Max
        { 932, 430 },
        { 844, 390 },
        { 568, 320 },
        { 800, 360 },
    };

    static readonly string[] Names = ["pause", "switch", "fire", "guns", "gauge"];

    /// <summary>True when the two rectangles share some area (touching edges do not count).</summary>
    static bool Overlap(Rect a, Rect b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    static List<string> Problems(IReadOnlyList<(string Name, Rect Bounds)> buttons, IReadOnlyList<(string Name, Rect Bounds)> hud, double w, double h)
    {
        var problems = new List<string>();
        for (int i = 0; i < buttons.Count; i++)
        {
            var (name, b) = buttons[i];
            if (b.Width < PhoneLayout.MinButton || b.Height < PhoneLayout.MinButton) problems.Add($"{name} is {b.Width:0.#}x{b.Height:0.#}");
            if (b.Left < 0 || b.Top < 0 || b.Right > w || b.Bottom > h) problems.Add($"{name} is off screen: {b}");
            for (int j = i + 1; j < buttons.Count; j++)
                if (Overlap(b, buttons[j].Bounds)) problems.Add($"{name} overlaps {buttons[j].Name}");
            foreach (var (hudName, r) in hud)
                if (Overlap(b, r)) problems.Add($"{name} overlaps the {hudName} {r}");
        }
        return problems;
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Buttons_ClearOfEachOtherAndTheHud_AtTheStart(double w, double h)
    {
        var s = new PhoneSession(PhoneSessionTests.ProvingGroundJson, 1);
        s.Frame(1 / 60.0, default, false, w, h);   // the help is showing
        var hud = s.HudRects;
        Assert.Contains(hud, r => r.Name == "help");
        var buttons = PhoneLayout.Buttons(w, h);
        Assert.Equal(Names, buttons.Select(b => b.Name));
        Assert.Empty(Problems(buttons, hud, w, h));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Buttons_ClearOfTheBossBar(double w, double h)
    {
        var s = new PhoneSession(PhoneSessionTests.ProvingGroundJson, 1);
        s.Frame(1 / 60.0, new TiltReading(0, 1, 0, 0, 0), false, w, h);
        PhoneSessionTests.ToBoss(s);
        s.Frame(1 / 60.0, new TiltReading(0, 1, 0, 0, 0), false, w, h);
        var hud = s.HudRects;
        Assert.Contains(hud, r => r.Name == "boss bar");
        Assert.Empty(Problems(PhoneLayout.Buttons(w, h), hud, w, h));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Buttons_PauseTopRight_SwitchAboveFire_GunsCentred(double w, double h)
    {
        var b = PhoneLayout.Buttons(w, h).ToDictionary(x => x.Name, x => x.Bounds);
        Assert.True(b["pause"].Right > w - 20 && b["pause"].Top < 20, "PAUSE in the top right corner");
        Assert.True(b["switch"].Bottom <= b["fire"].Top && b["switch"].Left < 20 && b["fire"].Left < 20, "SWITCH over FIRE at the left");
        Assert.True(b["fire"].Bottom > h - 10 && b["guns"].Bottom > h - 10 && b["gauge"].Bottom > h - 10, "FIRE, GUNS and the gauge along the bottom");
        Assert.True(b["guns"].Left > b["fire"].Right && b["gauge"].Left > b["guns"].Right, "left to right: FIRE, GUNS, gauge");
        Assert.Equal(w / 2, b["guns"].Left + b["guns"].Width / 2, 1);   // GUNS in the middle of the screen (the owner's "bottom centre")
        Assert.True(b["guns"].Width >= 88, $"GUNS is {b["guns"].Width:0.#} wide");
    }

    [Fact]
    public void Profile_HidesWeaponPanelAndDrivingDetail_AndLeavesRoomForPause()
    {
        var p = PhoneLayout.Profile;
        Assert.False(p.ShowWeaponPanel);
        Assert.False(p.ShowDrivingDetail);
        Assert.NotNull(p.SpeedAt);
        Assert.Equal(PhoneLayout.Margin + PhoneLayout.MinButton + PhoneLayout.Gap, p.ReadoutsInset);
    }

    [Fact]
    public void Buttons_ArePure()
    {
        Assert.Equal(PhoneLayout.Buttons(844, 390), PhoneLayout.Buttons(844, 390));
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void Hud_TheMirrorKeepsClearOfTheMovedReadouts(double w, double h)
    {
        // The readouts move in from the right edge for PAUSE; the mirror shrinks only where it would then touch them.
        var s = new PhoneSession(PhoneSessionTests.ProvingGroundJson, 1);
        s.Frame(1 / 60.0, default, false, w, h);
        var log = CanvasReplay.Run(s.Commands, s.Strings);
        var mirror = s.HudRects.Single(r => r.Name == "mirror").Bounds;
        foreach (var (label, size) in new[] { ("ARMOR 100", 13.0), ("SPARE CARS", 13.0), ("SCORE 00000", 18.0) })
        {
            string line = log.Single(l => l.StartsWith($"fillText \"{label}\""));
            var parts = line.Split(' ');
            double x = double.Parse(parts[^2], System.Globalization.CultureInfo.InvariantCulture);
            double baseline = double.Parse(parts[^1], System.Globalization.CultureInfo.InvariantCulture);
            bool beside = x >= mirror.Right, below = baseline - 0.75 * size * s.Renderer.Layout.K * s.Renderer.Layout.TextScale >= mirror.Bottom;
            Assert.True(beside || below, $"{label} at {x:0.#},{baseline:0.#} meets the mirror {mirror} at {w}x{h}");
        }
        if (w >= 900) Assert.Equal(1, s.Renderer.Layout.MirrorScale);   // the owner's phone keeps the full mirror
    }

    [Theory]
    [InlineData(956, 440)]
    [InlineData(932, 430)]
    [InlineData(844, 390)]
    [InlineData(800, 360)]
    // Not 568x320: with the text at twice its size the readouts reach the middle of the screen, and the boss bar keeps its
    // normal-text width (decision log, phone version).
    public void Hud_TheBossBarKeepsClearOfTheMovedReadouts(double w, double h)
    {
        var s = new PhoneSession(PhoneSessionTests.ProvingGroundJson, 1);
        s.Frame(1 / 60.0, new TiltReading(0, 1, 0, 0, 0), false, w, h);
        PhoneSessionTests.ToBoss(s);
        s.Frame(1 / 60.0, new TiltReading(0, 1, 0, 0, 0), false, w, h);
        var bar = s.HudRects.Single(r => r.Name == "boss bar").Bounds;
        var log = CanvasReplay.Run(s.Commands, s.Strings);
        foreach (string label in new[] { "ARMOR 100", "SPARE CARS" })
        {
            double x = double.Parse(log.Single(l => l.StartsWith($"fillText \"{label}\"")).Split(' ')[^2], System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(x >= bar.Right, $"{label} at {x:0.#} is under the boss bar ending at {bar.Right:0.#}");
        }
    }
}
