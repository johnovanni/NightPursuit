using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NightPursuit.Core.Audio;
using NightPursuit.Core.Missions;
using NightPursuit.Phone;
using NightPursuit.Render;
using NightPursuit.Render.Drawing;
#if DEBUG
using NightPursuit.Core.Control;
using NightPursuit.Core.Simulation;
#endif

namespace NightPursuit.Web;

/// <summary>
/// The bridge between the page (wwwroot/js) and the game. JavaScript calls the [JSExport] methods as
/// <c>exports.NightPursuit.Web.GameInterop.Name(...)</c>. Sizes are CSS pixels of the visible screen. One
/// <see cref="PhoneFlow"/> (built by <see cref="Boot"/>) says which screen shows and plays the missions; one
/// <see cref="TiltMapper"/> turns the phone's raw gravity readings into steering and pedals; one <see cref="PhoneSound"/>
/// decides each frame what should be heard.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class GameInterop
{
    static PhoneFlow? _flow;
    static MissionSet? _missions;
    static readonly PhoneSound Sound = new();
    static readonly TiltMapper Mapper = new();
    static TiltReading _tilt;
    static GlowQuality _glow;

    static PhoneFlow Flow => _flow ?? throw new InvalidOperationException("The game has not been booted (GameInterop.Boot).");

    /// <summary>Starts the page (the <c>start</c> function exported by main.js).</summary>
    [JSImport("start", "main")]
    internal static partial void Start();

    /// <summary>
    /// Builds the game: the bundled missions, the browser's storage (<see cref="WebStore"/>) and the flow, which opens the
    /// title, or the practice briefing of a <c>?mission=</c> test link. Called once, before the first frame.
    /// </summary>
    /// <param name="practiceId">The <c>?mission=</c> test link's name, or null.</param>
    /// <param name="isIPhone">The page runs on an iPhone (the SOUND row mentions the silent switch).</param>
    [JSExport]
    public static void Boot(string? practiceId, bool isIPhone)
    {
        if (_flow is not null) return;
        _missions = ReadMissions();
        // The roads are the same every game (seed 1, inside the flow); the clock only varies the boss's final crash.
        _flow = new PhoneFlow(_missions, new PhoneStorage(new WebStore()), () => Environment.TickCount & 0x7fffffff, practiceId)
        {
            IsIPhone = isIPhone,
            BuildVersion = VersionLine(typeof(GameInterop).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion),
        };
    }

    /// <summary>Every bundled mission file by its name without ".json" (the resources are named after the files).</summary>
    static MissionSet ReadMissions()
    {
        var assembly = typeof(GameInterop).Assembly;
        var json = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames())
        {
            if (!name.EndsWith(".json", StringComparison.Ordinal)) continue;
            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"The mission '{name}' could not be read.");
            using var reader = new StreamReader(stream);
            json[name[..^".json".Length]] = reader.ReadToEnd();
        }
        return new MissionSet(json);
    }

    /// <summary>"VERSION 0.1.0 · 3B01A66" from the informational version "0.1.0+3b01a66…" (the commit cut to 7 places).</summary>
    internal static string? VersionLine(string? informational)
    {
        if (string.IsNullOrWhiteSpace(informational)) return null;
        int plus = informational.IndexOf('+');
        string version = plus < 0 ? informational : informational[..plus];
        string commit = plus < 0 ? "" : informational[(plus + 1)..];
        if (commit.Length > 7) commit = commit[..7];
        return ("VERSION " + version + (commit.Length > 0 ? " · " + commit : "")).ToUpperInvariant();
    }

    // --- each animation frame ---------------------------------------------------------------------------------

    static readonly double[] Report = new double[FrameReport.Length];

    /// <summary>
    /// Replays a frame on the page's canvas (<c>replayFrame</c> in main.js). <paramref name="commands"/> is the recorder's own
    /// buffer, seen by JavaScript as a view of WebAssembly memory, valid only during the call; <paramref name="strings"/> is
    /// the string table, or null when it is the same as the previous frame's.
    /// </summary>
    [JSImport("replayFrame", "main")]
    internal static partial void ReplayFrame([JSMarshalAs<JSType.MemoryView>] Span<double> commands,
        [JSMarshalAs<JSType.Array<JSType.String>>] string[]? strings);

    /// <summary>
    /// One animation frame, in one call: maps the raw gravity reading through the tilt mapper (at the settings' steps),
    /// passes <paramref name="seconds"/> to the flow (which plays the mission, if one is on, and moves to the pause menu or
    /// the result when it ends), has the page replay the frame the mission recorded (<see cref="ReplayFrame"/>, with no copy
    /// of the commands; with no mission nothing is replayed and the page clears the canvas), lets the sound decide this
    /// frame's sounds, then returns the <see cref="FrameReport"/> (the same array each call).
    /// </summary>
    /// <param name="ax">accelerationIncludingGravity.x (and y, z), m/s².</param>
    /// <param name="angle">screen.orientation.angle, degrees.</param>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static double[] Frame(double seconds, double ax, double ay, double az, double angle, bool guns, double w, double h)
    {
        var flow = Flow;
        if (!(seconds > 0)) seconds = 0;
        // Cheap, and the steps can only change while paused or away from play.
        Mapper.SetSteps(flow.Settings.SteeringStep, flow.Settings.PedalStep);
        _tilt = Mapper.Map(ax, ay, az, angle, seconds);
        if (flow.Session is { } before && before.Glow != _glow) before.Glow = _glow;   // each mission's session starts at full
        flow.Frame(seconds, _tilt, guns, w, h);
        if (flow.Session is { } session)
        {
            var commands = session.CommandBuffer;
            // The JavaScript only reads the buffer; the marshaller takes a Span, not a ReadOnlySpan.
            ReplayFrame(MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(commands), commands.Length),
                session.StringsChanged ? session.Strings : null);
        }
        Sound.Update(flow, seconds);
        FrameReport.Write(flow, Sound, _tilt, Report);
        return Report;
    }

    /// <summary>The current screen's content (<see cref="ScreenModel.ToJson"/>): fetched when the report's FlowVersion changes.</summary>
    [JSExport]
    public static string ScreenJson() => Flow.Model.ToJson();

    /// <summary>A button of the current screen was tapped (its id from the model). Ids not on the screen do nothing.</summary>
    [JSExport]
    public static void Tap(string id) => Flow.Tap(id);

    /// <summary>This frame's one-off sounds: cue index, volume and pan each. Fetched only when the report's CueCount is above 0.</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static double[] Cues() => Sound.CueNumbers();

    /// <summary>0 getting ready for offline play, 1 ready, 2 not available (the title's line).</summary>
    [JSExport]
    public static void SetOffline(int status) => Flow.OfflineStatus = Math.Clamp(status, 0, 2);

    /// <summary>A new version is waiting: the title says so and shows UPDATE.</summary>
    [JSExport]
    public static void SetUpdateReady(bool ready) => Flow.UpdateReady = ready;

    /// <summary>Sound could not start: "SOUND COULD NOT START" on the screen in front and in the pause menu.</summary>
    [JSExport]
    public static void SoundFailed() => Flow.SoundFailed();

    /// <summary>
    /// The effect files' names without extension, by cue number (<c>(int)SoundCue</c>, as <see cref="Cues"/> sends them):
    /// sound.js loads <c>sounds/&lt;name&gt;.m4a</c> for each (tools/phone/convert-sounds.ps1 makes them from the WAVs).
    /// </summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] CueFiles() =>
        [.. Enum.GetValues<SoundCue>().Select(c => Path.GetFileNameWithoutExtension(SoundCues.FileName(c)))];

    // --- the briefing's boss portrait -----------------------------------------------------------------------------

    static readonly CommandRecorder PortraitRecorder = new();

    /// <summary>Replays the boss portrait on the briefing's canvas (<c>replayPortrait</c> in main.js), as <see cref="ReplayFrame"/>.</summary>
    [JSImport("replayPortrait", "main")]
    internal static partial void ReplayPortrait([JSMarshalAs<JSType.MemoryView>] Span<double> commands,
        [JSMarshalAs<JSType.Array<JSType.String>>] string[] strings);

    /// <summary>
    /// Records the boss portrait (<see cref="BossPortraitArt"/>, 300×180 units) for <paramref name="look"/> (the model's
    /// <c>portraitLook</c>) and has the page replay it. An unknown look draws nothing.
    /// </summary>
    [JSExport]
    public static void Portrait(int look)
    {
        if (!Enum.IsDefined((BossLook)look)) return;
        PortraitRecorder.Reset();
        BossPortraitArt.Draw(PortraitRecorder, (BossLook)look);
        var commands = PortraitRecorder.Buffer;
        ReplayPortrait(MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(commands), commands.Length), PortraitRecorder.Strings);
    }

    // --- the mission being played (nothing happens without one) ----------------------------------------------------

    /// <summary>SWITCH's and FIRE's labels: fetched when <see cref="FrameReport.LabelsVersion"/> changes (or a new mission starts).</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] Labels() => Flow.Session is { } s ? [s.SwitchLabel, s.FireLabel] : ["", ""];

    /// <summary>
    /// Takes the phone's current pose as neutral (the hold screen's tap, RECENTER). False when the reading could not be used
    /// or the phone is held too flat (<see cref="CalibrationTooFlat"/>; an earlier neutral stays).
    /// </summary>
    [JSExport]
    public static bool Calibrate(double ax, double ay, double az, double angle) => Mapper.Calibrate(ax, ay, az, angle);

    [JSExport]
    public static bool Calibrated() => Mapper.Calibrated;

    /// <summary>The latest <see cref="Calibrate"/> was refused because the phone was held too flat (the page then asks for
    /// it more upright).</summary>
    [JSExport]
    public static bool CalibrationTooFlat() => Mapper.LastRefusal == CalibrationRefusal.TooFlat;

    /// <summary>The session's state as a number: 0 Playing, 1 Paused, 2 Respawning, 3 Finale, 4 Completed, 5 GameOver,
    /// 6 Escaped; -1 with no mission.</summary>
    [JSExport]
    public static int State() => Flow.Session is { } s ? (int)s.State : -1;

    /// <summary>Pauses the mission (PAUSE, the page hidden, the phone upright, no motion readings); the flow shows the
    /// pause menu at the next frame.</summary>
    [JSExport]
    public static void Pause() => Flow.Session?.Pause();

    /// <summary>Resumes the mission (RECENTER's tap); the flow returns to play at the next frame.</summary>
    [JSExport]
    public static void Resume() => Flow.Session?.Resume();

    [JSExport]
    public static void SkipFinale() => Flow.Session?.SkipFinale();

    [JSExport]
    public static void Switch() => Flow.Session?.Switch();

    [JSExport]
    public static void FireSelected() => Flow.Session?.FireSelected();

    /// <summary>0 full glow, 1 no halo, 2 light (see <see cref="GlowQuality"/>), for every mission from now on.</summary>
    [JSExport]
    public static void SetGlow(int quality)
    {
        _glow = (GlowQuality)Math.Clamp(quality, 0, 2);
        if (_flow?.Session is { } s) s.Glow = _glow;
    }

    // --- layout -------------------------------------------------------------------------------------------------

    /// <summary>The latest frame's HUD rectangles as x, y, width, height each (none with no mission); names from
    /// <see cref="HudRectNames"/>.</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static double[] HudRects() => Flow.Session is { } s ? Flatten(s.HudRects) : [];

    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] HudRectNames() => Flow.Session is { } s ? [.. s.HudRects.Select(r => r.Name)] : [];

    /// <summary>Where the HTML controls go (x, y, width, height each): pause, switch, fire, guns, gauge.</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static double[] Buttons(double w, double h) => Flatten(PhoneLayout.Buttons(w, h));

    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] ButtonNames() => [.. PhoneLayout.Buttons(956, 440).Select(r => r.Name)];

    /// <summary>The HUD's usual text (13 units) in CSS pixels at this size, for the layout check.</summary>
    [JSExport]
    public static double HudTextPx(double w, double h) => 13 * HudLayout.ScaleFor(w, h) * PhoneLayout.TextScale(w, h);

    /// <summary>
    /// The layout check's screens (<see cref="LayoutSamples"/>): name, then the model's JSON, for each. Built from throwaway
    /// flows over in-memory stores; the player's game and storage are not touched.
    /// </summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] LayoutModels()
    {
        var samples = LayoutSamples.Build(_missions ?? ReadMissions());
        var a = new string[samples.Count * 2];
        for (int i = 0; i < samples.Count; i++)
        {
            a[2 * i] = samples[i].Name;
            a[2 * i + 1] = samples[i].Model.ToJson();
        }
        return a;
    }

    static double[] Flatten(IReadOnlyList<(string Name, Rect Bounds)> rects)
    {
        var a = new double[rects.Count * 4];
        for (int i = 0; i < rects.Count; i++)
        {
            var r = rects[i].Bounds;
            a[4 * i] = r.X;
            a[4 * i + 1] = r.Y;
            a[4 * i + 2] = r.Width;
            a[4 * i + 3] = r.Height;
        }
        return a;
    }

#if DEBUG
    /// <summary>
    /// Development only, never in the published site: jumps the mission being played to an end state so the finale, the
    /// results and the screens after them can be checked in a browser without playing. <paramref name="which"/>: "finale"
    /// (the boss is destroyed on the road; the finale follows on the next frames), "completed", "gameover", "escaped", or
    /// "skip" (the mission completed at once with full armor). The flow shows the result at the next frame. "boss" only
    /// moves the car to the end of the approach, so the boss appears at the next frame (the sound check's boss music).
    /// </summary>
    [JSExport]
    public static void ForceStateForDiagnostics(string which)
    {
        var session = Flow.Session ?? throw new InvalidOperationException("No mission is being played.");
        var run = session.Run;
        session.Resume();
        switch (which)
        {
            case "boss":
                run.World.Player.Distance += run.Director.DistanceRemaining(run.World);
                break;
            case "finale":
                run.World.Player.Distance += run.Director.DistanceRemaining(run.World);
                run.World.Player.Speed = 40;
                run.Update(ControlFrame.Empty, World.Step);
                if (run.Director.Boss is { } boss) run.World.Destroy(boss, KillCause.Missile);
                break;
            case "completed":
                run.ForceStateForDiagnostics(RunState.Completed);
                break;
            case "skip":
                run.World.Player.Armor = run.World.Player.Stats.Armor;
                run.ForceStateForDiagnostics(RunState.Completed);
                break;
            case "gameover":
                run.ForceStateForDiagnostics(RunState.GameOver);
                break;
            case "escaped":
                run.ForceStateForDiagnostics(RunState.Escaped);
                break;
            default:
                throw new ArgumentException($"Unknown state \"{which}\".", nameof(which));
        }
    }
#endif
}
