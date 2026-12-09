using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using NightPursuit.Phone;
using NightPursuit.Render;
#if DEBUG
using NightPursuit.Core.Control;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Simulation;
#endif

namespace NightPursuit.Web;

/// <summary>
/// The bridge between the page (wwwroot/js) and the game. JavaScript calls the [JSExport] methods as
/// <c>exports.NightPursuit.Web.GameInterop.Name(...)</c>. Sizes are CSS pixels of the visible screen. One
/// <see cref="PhoneSession"/> plays the Proving Ground; one <see cref="TiltMapper"/> turns the phone's raw gravity readings
/// into steering and pedals.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class GameInterop
{
    static readonly string MissionJson = ReadMission();
    static readonly PhoneSession Session = new(MissionJson, Environment.TickCount & 0x7fffffff);
    static readonly TiltMapper Mapper = new();
    static TiltReading _tilt;

    static string ReadMission()
    {
        using var stream = typeof(GameInterop).Assembly.GetManifestResourceStream("proving-ground.json")
            ?? throw new InvalidOperationException("The Proving Ground mission is not bundled.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Starts the page (the <c>start</c> function exported by main.js).</summary>
    [JSImport("start", "main")]
    internal static partial void Start();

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
    /// One animation frame, in one call: maps the raw gravity reading through the tilt mapper, runs
    /// <paramref name="seconds"/> of play, records the frame and has the page replay it (<see cref="ReplayFrame"/>, with no
    /// copy of the commands), then returns the <see cref="FrameReport"/> (the same array each call).
    /// </summary>
    /// <param name="ax">accelerationIncludingGravity.x (and y, z), m/s².</param>
    /// <param name="angle">screen.orientation.angle, degrees.</param>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static double[] Frame(double seconds, double ax, double ay, double az, double angle, bool guns, double w, double h)
    {
        _tilt = Mapper.Map(ax, ay, az, angle, seconds > 0 ? seconds : 0);
        Session.Frame(seconds, _tilt, guns, w, h);
        var commands = Session.CommandBuffer;
        // The JavaScript only reads the buffer; the marshaller takes a Span, not a ReadOnlySpan.
        ReplayFrame(MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(commands), commands.Length),
            Session.StringsChanged ? Session.Strings : null);
        FrameReport.Write(Session, _tilt, Report);
        return Report;
    }

    /// <summary>SWITCH's and FIRE's labels: fetched when <see cref="FrameReport.LabelsVersion"/> changes.</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] Labels() => [Session.SwitchLabel, Session.FireLabel];

    /// <summary>
    /// Takes the phone's current pose as neutral (the start tap, RECENTRE). False when the reading could not be used or the
    /// phone is held too flat (<see cref="CalibrationTooFlat"/>; an earlier neutral stays).
    /// </summary>
    [JSExport]
    public static bool Calibrate(double ax, double ay, double az, double angle) => Mapper.Calibrate(ax, ay, az, angle);

    [JSExport]
    public static bool Calibrated() => Mapper.Calibrated;

    /// <summary>The latest <see cref="Calibrate"/> was refused because the phone was held too flat (the page then asks for
    /// it more upright).</summary>
    [JSExport]
    public static bool CalibrationTooFlat() => Mapper.LastRefusal == CalibrationRefusal.TooFlat;

    // --- the session --------------------------------------------------------------------------------------------

    /// <summary>The session's state as a number: 0 Playing, 1 Paused, 2 Respawning, 3 Finale, 4 Completed, 5 GameOver, 6 Escaped.</summary>
    [JSExport]
    public static int State() => (int)Session.State;

    [JSExport]
    public static void Pause() => Session.Pause();

    [JSExport]
    public static void Resume() => Session.Resume();

    [JSExport]
    public static void Restart() => Session.Restart();

    [JSExport]
    public static bool CanRestart() => Session.CanRestart;

    [JSExport]
    public static void SkipFinale() => Session.SkipFinale();

    [JSExport]
    public static void Switch() => Session.Switch();

    [JSExport]
    public static void FireSelected() => Session.FireSelected();

    [JSExport]
    public static string ResultTitle() => Session.ResultTitle;

    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] ResultLines() => Session.ResultLines;

    /// <summary>0 full glow, 1 no halo, 2 light (see <see cref="GlowQuality"/>).</summary>
    [JSExport]
    public static void SetGlow(int quality) => Session.Glow = (GlowQuality)Math.Clamp(quality, 0, 2);

    // --- layout -------------------------------------------------------------------------------------------------

    /// <summary>The latest frame's HUD rectangles as x, y, width, height each; names from <see cref="HudRectNames"/>.</summary>
    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.Number>>]
    public static double[] HudRects() => Flatten(Session.HudRects);

    [JSExport]
    [return: JSMarshalAs<JSType.Array<JSType.String>>]
    public static string[] HudRectNames() => [.. Session.HudRects.Select(r => r.Name)];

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

    static double[] Flatten(IReadOnlyList<(string Name, Render.Drawing.Rect Bounds)> rects)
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
    /// Development only, never in the published site: jumps to an end state so the finale and the result overlay can be
    /// checked in a browser without playing the mission. <paramref name="which"/>: "finale" (the boss is destroyed on the
    /// road; the finale follows on the next frames), "completed", "gameover" or "escaped".
    /// </summary>
    [JSExport]
    public static void ForceStateForDiagnostics(string which)
    {
        var run = Session.Run;
        Session.Resume();
        switch (which)
        {
            case "finale":
                run.World.Player.Distance += run.Director.DistanceRemaining(run.World);
                run.World.Player.Speed = 40;
                run.Update(ControlFrame.Empty, World.Step);
                if (run.Director.Boss is { } boss) run.World.Destroy(boss, KillCause.Missile);
                break;
            case "completed":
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
