using NightPursuit.Core.Audio;

namespace NightPursuit.Phone;

/// <summary>
/// What the page needs from the game each frame besides the drawing, as one array of numbers so it takes one call between
/// JavaScript and WebAssembly: the session's state, the tilt the gauge shows, the GUNS and FIRE buttons' state, the
/// times for <c>?stats</c> and the labels' version (the page fetches the label strings only when it changes); then the
/// flow's screen and version (the page fetches the screen's model only when the version changes), the sound settings,
/// the music, the number of one-off sounds, the steady sounds and where full steering is (the gauge's marks).
/// main.js reads the same indexes (the R object there): change the two together.
/// </summary>
public static class FrameReport
{
    public const int State = 0, WheelDeg = 1, PitchDeg = 2, Steer = 3, Gas = 4, Brake = 5, FireReady = 6, GunHeat = 7,
        GunsLocked = 8, UpdateMs = 9, DrawMs = 10, LabelsVersion = 11;

    // Stage 2: the screen, the sound settings, the music and the steady sounds (§6.5).
    public const int Screen = 12, FlowVersion = 13, SoundOn = 14, MusicVolume = 15, EffectsVolume = 16, Music = 17,
        MusicLevel = 18, MusicGeneration = 19, CueCount = 20, EngineOn = 21, Speed01 = 22, Throttle01 = 23, Punctured = 24,
        OffRoad01 = 25, Skid01 = 26, Siren01 = 27, SirenPan = 28, Whine01 = 29, WhineCloseness01 = 30, SteerFullDeg = 31;

    /// <summary>How many numbers the report has.</summary>
    public const int Length = 32;

    /// <summary>
    /// The full report: the frame's numbers (State is -1 and the tilt, gun and time fields 0 with no session), the screen,
    /// the sound settings and what <paramref name="sound"/> decided this frame. The steady sounds are 0 when sound is off.
    /// </summary>
    public static void Write(PhoneFlow flow, PhoneSound sound, TiltReading tilt, Span<double> into)
    {
        if (into.Length < Length) throw new ArgumentException($"The report needs {Length} numbers.", nameof(into));
        into.Slice(0, Length).Clear();
        if (flow.Session is { } session)
        {
            WriteSession(session, tilt, into);
        }
        else into[State] = -1;
        into[Screen] = (int)flow.Current;
        into[FlowVersion] = flow.Version;
        var game = flow.Settings.Game;
        into[SoundOn] = game.SoundOn ? 1 : 0;
        into[MusicVolume] = game.MusicVolume;
        into[EffectsVolume] = game.EffectsVolume;
        into[Music] = (int)sound.Music;
        into[MusicLevel] = sound.MusicLevel;
        into[MusicGeneration] = sound.MusicGeneration;
        into[CueCount] = sound.Cues.Count;
        WriteLive(sound.Live, into);
        into[SteerFullDeg] = TiltSteps.SteerFullDeg(flow.Settings.SteeringStep);
    }

    /// <summary>The steady sounds' part of the report (sound.js reads each by its index).</summary>
    internal static void WriteLive(LiveState live, Span<double> into)
    {
        into[EngineOn] = live.EngineOn ? 1 : 0;
        into[Speed01] = live.Speed01;
        into[Throttle01] = live.Throttle01;
        into[Punctured] = live.Punctured ? 1 : 0;
        into[OffRoad01] = live.OffRoad01;
        into[Skid01] = live.Skid01;
        into[Siren01] = live.Siren01;
        into[SirenPan] = live.SirenPan;
        into[Whine01] = live.Whine01;
        into[WhineCloseness01] = live.WhineCloseness01;
    }

    /// <summary>The session's part of the report: its state, the tilt, the buttons, the times and the labels' version.</summary>
    static void WriteSession(PhoneSession session, TiltReading tilt, Span<double> into)
    {
        into[State] = (int)session.State;
        into[WheelDeg] = tilt.WheelDeg;
        into[PitchDeg] = tilt.PitchDeg;
        into[Steer] = tilt.Steer;
        into[Gas] = tilt.Gas;
        into[Brake] = tilt.Brake;
        into[FireReady] = session.FireReady ? 1 : 0;
        into[GunHeat] = session.GunHeat;
        into[GunsLocked] = session.GunsLocked ? 1 : 0;
        into[UpdateMs] = session.LastUpdateMs;
        into[DrawMs] = session.LastDrawMs;
        into[LabelsVersion] = session.LabelsVersion;
    }
}
