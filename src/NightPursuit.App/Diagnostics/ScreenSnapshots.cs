using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NightPursuit.App.Rendering;
using NightPursuit.Render;
using NightPursuit.App.Screens;
using NightPursuit.Core.Control;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;

namespace NightPursuit.App.Diagnostics;

/// <summary>
/// <c>--snapshot out.png --screen name[,name] [--mission m] [--size WxH[,WxH]] [--text-size normal|large|largest[,...]]</c>: drives a fresh
/// screen flow through its public API to each named screen and renders the game view with the screen host over it, as the
/// window shows them. The flow saves to a <see cref="MemoryGameStore"/> (never the real data folder) and starts with a sample
/// table of 7 high scores. Without <c>--mission</c> the game is the campaign; with it, a practice game of that mission.
/// With several screens, out.png becomes out-&lt;screen&gt;.png, as for <c>--scene</c>.
/// </summary>
public static class ScreenSnapshots
{
    const double Dt = 1.0 / 120;
    const double DriveSeconds = 12;   // as the --scene default: far enough along that the frozen road behind a screen is real road

    static readonly string[] ScreenNames = { "title", "settings", "pause", "quit", "briefing", "briefing-all", "controls", "complete", "complete-extra", "mission-failed", "gameover", "ended", "finished", "initials", "highscores" };
    const string BriefingAll = "briefing-all";

    // Made up for the pictures: initials, score, mission reached, finished all six.
    static readonly HighScoreEntry[] SampleScores =
    {
        new("ACE", 52400, 6, true), new("RJK", 41850, 5, false), new("MOX", 33120, 4, false), new("DEV", 26700, 4, false),
        new("LUZ", 18900, 3, false), new("TOM", 9450, 2, false), new("KAI", 4200, 1, false),
    };

    public static int Run(string path, string[] args)
    {
        string[] requested = (DiagnosticsRunner.Arg(args, "--screen") ?? "").Split(',');
        foreach (string screen in requested)
            if (Array.IndexOf(ScreenNames, screen) < 0)
            {
                DiagnosticsRunner.Error($"Unknown screen '{screen}'. Known screens: {string.Join(", ", ScreenNames)}");
                return 2;
            }
        // briefing-all is one briefing per campaign mission: briefing-1 to briefing-N (so out.png becomes out-briefing-1.png ...).
        string[] screens = requested.SelectMany(n => n == BriefingAll
            ? Enumerable.Range(1, Campaign.MissionIds.Length).Select(i => "briefing-" + i)
            : new[] { n }).ToArray();

        string? mission = DiagnosticsRunner.Arg(args, "--mission");
        if (mission is not null && (mission.Length == 0 || !mission.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-')))
        {
            DiagnosticsRunner.Error($"--mission needs a mission name of letters, digits and '-' only, e.g. mission-01, not '{mission}'");
            return 2;
        }

        if (!DiagnosticsRunner.TryParseSizes(args, 1280, 720, out var sizes) || !DiagnosticsRunner.TryParseTextSizes(args, out var textSizes)) return 2;

        var campaign = Campaign.MissionIds.Select(LoadMission).ToArray();
        MissionDefinition? practice = mission is null ? null : LoadMission(mission);

        foreach (string screen in screens)
        {
            string file = screens.Length > 1 ? DiagnosticsRunner.WithSuffix(path, screen) : path;
            foreach (var textSize in textSizes)
            {
                // Each text size is its own fresh drive (the flow's settings are the text size); the window sizes then reuse it.
                var view = new GameView { State = { ShowHelp = false } };
                var flow = NewFlow(campaign, practice, textSize);
                DriveTo(flow, screen, view, practice is not null, screen.StartsWith("briefing-", StringComparison.Ordinal) ? int.Parse(screen[9..], CultureInfo.InvariantCulture) - 1 : -1);
                foreach (var (width, height) in sizes)
                {
                    string named = DiagnosticsRunner.WithSuffix(DiagnosticsRunner.WithSuffix(file, textSizes.Count > 1 ? DiagnosticsRunner.TextSizeNames[(int)textSize] : null),
                                                                sizes.Count > 1 ? $"{width}x{height}" : null);
                    Render(flow, view, width, height, named);
                }
            }
        }
        return 0;
    }

    /// <summary>
    /// The stress pass over the screens: every screen name (briefing-all as its six briefings) at every window size and every
    /// text size, drawn but not saved. Any exception counts as a failure.
    /// </summary>
    internal static (int Frames, int Failures, List<string> Messages) StressScreens(IReadOnlyList<(int W, int H)> sizes)
    {
        var campaign = Campaign.MissionIds.Select(LoadMission).ToArray();
        string[] screens = ScreenNames.SelectMany(n => n == BriefingAll
            ? Enumerable.Range(1, Campaign.MissionIds.Length).Select(i => "briefing-" + i)
            : new[] { n }).ToArray();
        int frames = 0, failures = 0;
        var messages = new List<string>();
        foreach (string screen in screens)
        {
            DiagnosticsRunner.Progress($"stress screen {screen}");
            foreach (var textSize in new[] { TextSize.Normal, TextSize.Large, TextSize.Largest })
            {
                try
                {
                    var view = new GameView { State = { ShowHelp = false } };
                    var flow = NewFlow(campaign, null, textSize);
                    DriveTo(flow, screen, view, false, screen.StartsWith("briefing-", StringComparison.Ordinal) ? int.Parse(screen[9..], CultureInfo.InvariantCulture) - 1 : -1);
                    foreach (var (width, height) in sizes)
                    {
                        frames++;
                        try { Render(flow, view, width, height, null); }
                        catch (Exception ex)
                        {
                            failures++;
                            if (messages.Count < 10) messages.Add($"screen {screen} {textSize} {width}x{height}: {ex.GetType().Name}: {ex.Message}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    failures++;
                    if (messages.Count < 10) messages.Add($"screen {screen} {textSize} (driving): {ex.GetType().Name}: {ex.Message}");
                }
            }
        }
        return (frames, failures, messages);
    }

    static ScreenFlow NewFlow(MissionDefinition[] campaign, MissionDefinition? practice, TextSize textSize)
    {
        var settings = new GameSettings { TextSize = textSize };
        var feel = new FeelSettings { SpeedSensitiveSteering = settings.LighterSteering };
        var scores = new HighScoreTable();
        foreach (var entry in SampleScores) scores.Add(entry);
        return new ScreenFlow(
            isPractice => isPractice && practice is not null
                ? new Game(new[] { practice }, feel, settings, practice: true)
                : new Game(campaign, feel, settings),
            feel, settings, scores, new MemoryGameStore());
    }

    /// <summary>Presses the keys a player would to reach <paramref name="screen"/>, from the title.</summary>
    static void DriveTo(ScreenFlow flow, string screen, GameView view, bool practice, int briefingOf)
    {
        if (briefingOf >= 0)
        {
            Choose(flow, "start");
            Expect(flow, Screen.Briefing, screen);
            ShowMissionBriefing(flow, briefingOf);
            return;
        }
        switch (screen)
        {
            case "title":
                break;
            case "briefing":
                if (practice) flow.StartGame(practice: true);
                else Choose(flow, "start");
                Expect(flow, Screen.Briefing, screen);
                break;
            case "settings":
                Choose(flow, "settings");
                Expect(flow, Screen.Settings, screen);
                break;
            case "pause":
            case "quit":
                Play(flow, view, practice);
                flow.HandleGameAction(new GameAction(ActionKind.Pause));
                flow.Update(ControlFrame.Empty, 0);
                Expect(flow, Screen.Pause, screen);
                if (screen == "quit")
                {
                    Choose(flow, "quit");
                    Expect(flow, Screen.QuitConfirm, screen);
                }
                break;
            case "controls":
                Play(flow, view, practice);
                flow.HandleGameAction(new GameAction(ActionKind.ToggleHelp));   // F1 in play: pauses and opens the controls
                Expect(flow, Screen.Controls, screen);
                break;
            case "complete":
                Play(flow, view, practice);
                ForceStage(flow, GameStage.MissionComplete, practice ? 0 : 3, 31250);
                break;
            case "complete-extra":   // the bonus passed 25,000: "EXTRA CAR" under the bonus lines
                Play(flow, view, practice);
                ForceStage(flow, GameStage.MissionComplete, practice ? 0 : 3, 26250, extraCars: 1);
                break;
            case "mission-failed":
                Play(flow, view, practice);
                ForceStage(flow, GameStage.MissionFailed, practice ? 0 : 2, 9850);
                break;
            case "gameover":
                Play(flow, view, practice);
                ForceStage(flow, GameStage.GameOver, practice ? 0 : 2, 7200);
                break;
            case "ended":
                Play(flow, view, practice);
                flow.HandleGameAction(new GameAction(ActionKind.Pause));
                flow.Update(ControlFrame.Empty, 0);
                Choose(flow, "quit");
                Choose(flow, "yes");   // "YES, QUIT"
                Expect(flow, Screen.GameOver, screen);
                break;
            case "finished":
                Play(flow, view, practice);
                ForceStage(flow, GameStage.Finished, practice ? 0 : 5, 61000);
                break;
            case "initials":
            case "highscores":
                Play(flow, view, practice);
                ForceStage(flow, GameStage.GameOver, practice ? 0 : 2, 30000);   // a score that makes rank 4 of the sample table
                flow.Handle(new MenuKey(MenuInput.Confirm));
                Expect(flow, Screen.EnterInitials, screen);
                flow.Handle(new MenuKey(MenuInput.Letter, 'M'));
                flow.Handle(new MenuKey(MenuInput.Letter, 'J'));
                flow.Handle(new MenuKey(MenuInput.Left));   // MJA, cursor on the J
                if (screen == "highscores")
                {
                    flow.Handle(new MenuKey(MenuInput.Confirm));
                    Expect(flow, Screen.HighScores, screen);
                }
                break;
        }
    }

    /// <summary>
    /// Puts the playing game into a result stage as the player would see it, without playing it: the diagnostic sets the game's own
    /// state (stage, mission index, score, a sample bonus), then lets the flow notice it on its next update.
    /// </summary>
    static void ForceStage(ScreenFlow flow, GameStage stage, int missionIndex, int score, int extraCars = 0)
    {
        var game = flow.Game!;
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        typeof(Game).GetProperty(nameof(Game.MissionIndex), Any)!.SetValue(game, missionIndex);
        typeof(Game).GetField("_score", Any)!.SetValue(game, score);
        typeof(Game).GetField("_spareCars", Any)!.SetValue(game, 2);
        if (stage == GameStage.MissionComplete)
            typeof(Game).GetProperty(nameof(Game.LastBonus), Any)!.SetValue(game, MissionBonus.For(game.Mission, 62.7, carLost: false));
        typeof(Game).GetProperty(nameof(Game.LastExtraCars), Any)!.SetValue(game, extraCars);
        typeof(Game).GetProperty(nameof(Game.Stage), Any)!.SetValue(game, stage);
        flow.Update(ControlFrame.Empty, 0);
        Expect(flow, stage switch
        {
            GameStage.MissionComplete => Screen.MissionComplete, GameStage.GameOver => Screen.GameOver,
            GameStage.MissionFailed => Screen.MissionFailed, _ => Screen.Finished,
        }, stage.ToString());
    }

    /// <summary>
    /// Starts the game, confirms the briefing and drives a while on the autopilot. The campaign starts from the title's
    /// START GAME; a practice game (--mission) is started as the App starts it.
    /// </summary>
    static void Play(ScreenFlow flow, GameView view, bool practice)
    {
        if (practice) flow.StartGame(practice: true);
        else Choose(flow, "start");
        Expect(flow, Screen.Briefing, "briefing");
        flow.Handle(new MenuKey(MenuInput.Confirm));
        Expect(flow, Screen.Play, "play");
        for (double t = 0; t < DriveSeconds; t += Dt)
        {
            var world = flow.Game!.Run!.World;
            flow.Update(Autopilot.Next(world), Dt);
            if (flow.ShowIntroHelp) flow.IntroHelpSeen();   // the autopilot presses gas
            view.State.Effects.Absorb(flow.Game.Run.World);
            view.State.Effects.Update(Dt);
        }
        Expect(flow, Screen.Play, "play");
    }

    /// <summary>
    /// Makes the campaign game's briefing the one for mission <paramref name="index"/> (0-based), as a player would see it after
    /// finishing the missions before it, without playing them: the diagnostic sets the game's own state (a sample score and
    /// spare cars from mission 2 on). The last one also shows a sample notice, to check that a notice fits under the rest.
    /// </summary>
    static void ShowMissionBriefing(ScreenFlow flow, int index)
    {
        var game = flow.Game!;
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        typeof(Game).GetProperty(nameof(Game.MissionIndex), Any)!.SetValue(game, index);
        if (index > 0)
        {
            typeof(Game).GetField("_score", Any)!.SetValue(game, 4200 * index);
            typeof(Game).GetField("_spareCars", Any)!.SetValue(game, 2);
        }
        if (index == game.Missions.Count - 1) flow.ShowNotice("SAMPLE NOTICE: THIS LINE IS ONLY IN THE DIAGNOSTIC PICTURE.");
    }

    /// <summary>Moves the menu down to the item <paramref name="id"/> and confirms it.</summary>
    static void Choose(ScreenFlow flow, string id)
    {
        for (int i = 0; flow.Menu!.Current.Id != id; i++)
        {
            if (i > flow.Menu.Items.Count) throw new InvalidOperationException($"the {flow.Current} menu has no '{id}' item");
            flow.Handle(new MenuKey(MenuInput.Down));
        }
        flow.Handle(new MenuKey(MenuInput.Confirm));
    }

    static void Expect(ScreenFlow flow, Screen expected, string step)
    {
        if (flow.Current != expected)
            throw new InvalidOperationException($"driving to '{step}' ended on the {flow.Current} screen, not {expected}");
    }

    /// <summary>Renders the game view and the screen host in one grid, as the window stacks them.</summary>
    static void Render(ScreenFlow flow, GameView view, int width, int height, string? path)
    {
        view.State.Run = flow.Game?.Run;
        view.State.ShowHelp = flow.ShowIntroHelp && flow.Current == Screen.Play;
        view.State.ShakeEnabled = flow.Settings.ScreenShake;
        view.State.Notice = flow.Current == Screen.Play ? flow.Notice : null;
        view.State.Covered = flow.Current != Screen.Play;
        view.State.TextScale = flow.Settings.TextScale;
        var host = new ScreenHost();
        host.Show(flow);
        var grid = new Grid { Width = width, Height = height, Background = Brushes.Black };
        grid.Children.Add(view);
        grid.Children.Add(host);

        RenderTargetBitmap bitmap;
        try
        {
            grid.Measure(new Size(width, height));
            grid.Arrange(new Rect(0, 0, width, height));
            grid.UpdateLayout();
            bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(grid);
        }
        finally { grid.Children.Clear(); }   // the view is reused for the next window size, so free it from this grid
        if (path is null) return;   // the stress pass only draws

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var file = File.Create(path);
        encoder.Save(file);
    }

    static MissionDefinition LoadMission(string name) =>
        MissionLoader.LoadFile(Path.Combine(AppContext.BaseDirectory, "content", "missions", name + ".json"));
}
