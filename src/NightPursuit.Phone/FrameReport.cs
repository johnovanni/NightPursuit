namespace NightPursuit.Phone;

/// <summary>
/// What the page needs from the game each frame besides the drawing, as one array of numbers so it takes one call between
/// JavaScript and WebAssembly: the session's state, the tilt the gauge shows, the GUNS and FIRE buttons' state, the
/// times for <c>?stats</c>, and the labels' version (the page fetches the label strings only when it changes).
/// main.js reads the same indexes (the R object there): change the two together.
/// </summary>
public static class FrameReport
{
    public const int State = 0, WheelDeg = 1, PitchDeg = 2, Steer = 3, Gas = 4, Brake = 5, FireReady = 6, GunHeat = 7,
        GunsLocked = 8, UpdateMs = 9, DrawMs = 10, LabelsVersion = 11;

    /// <summary>How many numbers the report has.</summary>
    public const int Length = 12;

    /// <summary>Writes the report for the latest frame into <paramref name="into"/> (at least <see cref="Length"/> long).</summary>
    public static void Write(PhoneSession session, TiltReading tilt, Span<double> into)
    {
        if (into.Length < Length) throw new ArgumentException($"The report needs {Length} numbers.", nameof(into));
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
