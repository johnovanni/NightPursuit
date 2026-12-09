using System.Diagnostics;
using NightPursuit.Core.Common;
using NightPursuit.Core.Control;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;
using NightPursuit.Render;
using NightPursuit.Render.Drawing;

namespace NightPursuit.Phone;

/// <summary>The session's state, as the page shows it. Paused also covers a pause during a respawn.</summary>
public enum PhoneState { Playing, Paused, Respawning, Finale, Completed, GameOver, Escaped }

/// <summary>
/// One mission played on the phone. Each animation frame the page passes the elapsed time, the tilt and whether GUNS is
/// held; the session runs the mission (Core's fixed steps and 0.25 s stall cap), advances the effects and draws the frame
/// into a command buffer that the page replays on its canvas. The other buttons call <see cref="Switch"/>,
/// <see cref="FireSelected"/>, <see cref="Pause"/> and so on between frames.
/// </summary>
public sealed class PhoneSession
{
    readonly MissionDefinition _def;
    readonly MissionRun _run;
    readonly FrameRenderer _renderer = new();
    readonly CommandRecorder _recorder = new();
    readonly FrameState _state = new() { Labels = PhoneLabels.Labels, Profile = PhoneLayout.Profile };
    TouchWeapons _weapons = new();
    bool _paused;              // the page's pause; MissionRun cannot pause a respawn, so the session holds it here
    bool _helpShowing = true;  // the controls help, until the first gas (as on Windows)
    bool _fireLatch;           // after a pause, a restart or a respawn, GUNS stays off until it is let go (as GameLoop's)
    double[]? _commands;
    string[]? _strings;
    readonly List<string> _lastStrings = [];   // the previous frame's string table, to tell whether it changed
    string _switchLabel = "", _fireLabel = "";  // the labels last seen, to tell when they change

    /// <param name="missionJson">The mission file's text (the Proving Ground).</param>
    /// <param name="seed">Seeds the world and the boss's crash.</param>
    public PhoneSession(string missionJson, int seed)
    {
        _def = MissionLoader.Load(missionJson, "mission");
        var finales = new FinalePicker(new SeededRng(seed));
        _run = new MissionRun(_def, new FeelSettings(), seed, new RunStart(), finales.Next);
    }

    internal MissionRun Run => _run;
    internal FrameRenderer Renderer => _renderer;

    public PhoneState State => _paused ? PhoneState.Paused : _run.State switch
    {
        RunState.Paused => PhoneState.Paused,
        RunState.Respawning => PhoneState.Respawning,
        RunState.Finale => PhoneState.Finale,
        RunState.Completed => PhoneState.Completed,
        RunState.GameOver => PhoneState.GameOver,
        RunState.Escaped => PhoneState.Escaped,
        _ => PhoneState.Playing,
    };

    /// <summary>The road is behind the page's pause menu or result overlay: the frozen world's text overlays are left out.</summary>
    bool Covered => State is PhoneState.Paused or PhoneState.Completed or PhoneState.GameOver or PhoneState.Escaped;

    /// <summary>Runs <paramref name="seconds"/> of play (none while paused or over) and records the frame at the given size.</summary>
    /// <param name="seconds">Time since the last frame. Not a number or below 0 counts as 0; Core caps a long stall at 0.25 s.</param>
    /// <param name="tilt">The tilt, already mapped (<see cref="TiltMapper"/>).</param>
    /// <param name="guns">GUNS is held.</param>
    /// <param name="width">The canvas's width in CSS pixels.</param>
    /// <param name="height">The canvas's height in CSS pixels.</param>
    public void Frame(double seconds, TiltReading tilt, bool guns, double width, double height)
    {
        if (!(seconds >= 0)) seconds = 0;   // NaN too
        if (_fireLatch)
        {
            if (guns) guns = false;
            else _fireLatch = false;
        }
        long start = Stopwatch.GetTimestamp();
        if (!_paused)
        {
            if (_helpShowing && !Covered && tilt.Gas > 0.2) _helpShowing = false;   // tilt away to start
            _run.Update(new ControlFrame
            {
                PadConnected = true, PadSteer = tilt.Steer, PadGas = tilt.Gas, PadBrake = tilt.Brake, Fire = guns,
            }, seconds);
        }
        bool covered = Covered;
        if (State is not (PhoneState.Playing or PhoneState.Finale)) _fireLatch = true;
        _state.Run = _run;
        _state.Covered = covered;
        _state.ShowHelp = _helpShowing && !covered;
        _state.Effects.Absorb(_run.World);   // a restarted run's new world clears the old effects
        if (!covered) _state.Effects.Update(seconds);   // behind the pause menu or the result the road is frozen, explosions included
        LastUpdateMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        start = Stopwatch.GetTimestamp();
        _state.TextScale = width > 0 && height > 0 ? PhoneLayout.TextScale(width, height) : 1;
        _recorder.Reset();
        _renderer.Draw(_recorder, width, height, 1, _state);
        _commands = null;
        _strings = null;
        LastDrawMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        StringsChanged = TakeNewStrings();
        string sw = SwitchLabel, fire = FireLabel;
        if (sw != _switchLabel || fire != _fireLabel)
        {
            _switchLabel = sw;
            _fireLabel = fire;
            LabelsVersion++;
        }
    }

    /// <summary>Whether this frame's string table differs from the previous frame's (and remembers this one).</summary>
    bool TakeNewStrings()
    {
        int count = _recorder.StringCount;
        bool same = count == _lastStrings.Count;
        for (int i = 0; same && i < count; i++) same = string.Equals(_recorder.GetString(i), _lastStrings[i], StringComparison.Ordinal);
        if (same) return false;
        _lastStrings.Clear();
        for (int i = 0; i < count; i++) _lastStrings.Add(_recorder.GetString(i));
        return true;
    }

    /// <summary>
    /// The latest frame's draw commands without a copy: the recorder's own buffer, valid until the next <see cref="Frame"/>.
    /// The page reads it straight from WebAssembly memory.
    /// </summary>
    public ReadOnlySpan<double> CommandBuffer => _recorder.Buffer;

    /// <summary>
    /// The latest frame's string table is not the same as the frame before's (a different count, or any string differs).
    /// The first frame with any text counts as changed. The page fetches <see cref="Strings"/> only then.
    /// </summary>
    public bool StringsChanged { get; private set; }

    /// <summary>
    /// Goes up by one whenever <see cref="SwitchLabel"/> or <see cref="FireLabel"/> changed since the frame before
    /// (checked at the end of each <see cref="Frame"/>, so a change made between frames shows in the next frame's count).
    /// The page fetches the labels only when it changes.
    /// </summary>
    public int LabelsVersion { get; private set; }

    /// <summary>The latest frame's draw commands (the format is in <see cref="CommandRecorder"/>'s header). A new array per frame.</summary>
    public double[] Commands => _commands ??= _recorder.ToArray();

    /// <summary>The latest frame's string table, which the text commands index.</summary>
    public string[] Strings => _strings ??= _recorder.Strings;

    /// <summary>Pauses play, a respawn or the finale (the page's PAUSE button, or the page being hidden).</summary>
    public void Pause()
    {
        if (State is not (PhoneState.Playing or PhoneState.Respawning or PhoneState.Finale)) return;
        if (_run.State is RunState.Playing or RunState.Finale) _run.Handle(new GameAction(ActionKind.Pause));
        _paused = true;
    }

    public void Resume()
    {
        if (!_paused) return;
        _paused = false;
        _fireLatch = true;
        if (_run.State == RunState.Paused) _run.Handle(new GameAction(ActionKind.Pause));
    }

    /// <summary>Whether <see cref="Restart"/> would start the mission over now: paused (not during a respawn) or over.</summary>
    public bool CanRestart => _run.CanRestart;

    /// <summary>
    /// Starts the mission over: from the pause menu (RESTART) or the result (PLAY AGAIN). Paused during a respawn, Core says to
    /// wait for the new car and the game stays paused. While playing it does nothing.
    /// </summary>
    public void Restart()
    {
        if (!_paused && !_run.CanRestart) return;
        if (!_run.CanRestart)
        {
            _run.Handle(new GameAction(ActionKind.Restart));   // "RESTART AFTER THE RESPAWN"
            return;
        }
        _run.Handle(new GameAction(ActionKind.Restart));
        _paused = false;
        _fireLatch = true;
        _weapons = new TouchWeapons();
    }

    /// <summary>Skips the boss's crash (a tap anywhere in the finale, after its first second).</summary>
    public void SkipFinale()
    {
        if (State == PhoneState.Finale) _run.Handle(new GameAction(ActionKind.SkipFinale));
    }

    /// <summary>SWITCH: the next weapon that has charges.</summary>
    public void Switch()
    {
        if (!Covered) _weapons.Switch(_run.World.Loadout);
    }

    /// <summary>FIRE: uses the selected weapon when it is ready (in play only; a weapon cooling down does nothing).</summary>
    public void FireSelected()
    {
        if (State != PhoneState.Playing || !FireReady) return;
        foreach (var action in _weapons.Fire(_run.World.Loadout)) _run.Handle(action);
    }

    public string SwitchLabel => _weapons.SwitchLabel(_run.World.Loadout);
    public string FireLabel => _weapons.FireLabel(_run.World.Loadout);
    public bool FireReady => _weapons.FireReady(_run.World.Loadout);

    /// <summary>The guns' heat, 0..1, for the GUNS button.</summary>
    public double GunHeat => _run.World.Loadout.Guns.Heat;
    /// <summary>The guns overheated and are locked until they cool.</summary>
    public bool GunsLocked => _run.World.Loadout.Guns.Locked;

    /// <summary>The result overlay's title, or "" while the mission is not over.</summary>
    public string ResultTitle => _run.State switch
    {
        RunState.Completed => "MISSION COMPLETE",
        RunState.GameOver => "GAME OVER",
        RunState.Escaped => "MISSION FAILED",
        _ => "",
    };

    /// <summary>The result overlay's lines: what happened, the bonus and the score. Empty while the mission is not over.</summary>
    public string[] ResultLines
    {
        get
        {
            var w = _run.World;
            switch (_run.State)
            {
                case RunState.Completed:
                {
                    var lines = new List<string>();
                    if (_def.Boss is { } boss) lines.Add($"{boss.Name.ToUpperInvariant()} DESTROYED");
                    var bonus = MissionBonus.For(_def, w.Player.Armor, w.Player.CarsLost > 0);
                    lines.Add(BonusLine("MISSION BONUS", bonus.Base));
                    lines.Add(BonusLine($"ARMOR LEFT {bonus.ArmorLeft} X 10", bonus.ArmorPoints));
                    lines.Add(BonusLine(bonus.NoCarLost ? "NO CAR LOST" : "A CAR WAS LOST", bonus.CleanPoints));
                    lines.Add($"SCORE {w.Score + bonus.Total:00000}");
                    return [.. lines];
                }
                case RunState.GameOver:
                    return ["YOUR LAST CAR WAS WRECKED", $"FINAL SCORE {w.Score:00000}"];
                case RunState.Escaped:
                    return ["THE BOSS ESCAPED", $"SCORE {w.Score:00000}"];
                default:
                    return [];
            }
        }
    }

    // As the Windows result screen: the label in a 22-place column, the amount right-aligned in 6 (the page uses a monospaced font).
    static string BonusLine(string label, int points) => label.PadRight(22) + ("+" + points).PadLeft(6);

    /// <summary>The HUD's rectangles in the latest frame (see <see cref="FrameRenderer.HudRects"/>), for the page's layout check.</summary>
    public IReadOnlyList<(string Name, Rect Bounds)> HudRects => _renderer.HudRects();

    /// <summary>How much of the line art's glow is drawn (a slow phone draws less).</summary>
    public GlowQuality Glow
    {
        get => _state.Glow;
        set => _state.Glow = value;
    }

    /// <summary>Milliseconds the latest frame spent running the game (and its effects).</summary>
    public double LastUpdateMs { get; private set; }

    /// <summary>Milliseconds the latest frame spent recording its drawing.</summary>
    public double LastDrawMs { get; private set; }
}
