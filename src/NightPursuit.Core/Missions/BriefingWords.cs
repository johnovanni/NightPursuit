using System.Globalization;
using NightPursuit.Core.Police;

namespace NightPursuit.Core.Missions;

/// <summary>
/// The words of a mission briefing, shared by the Windows and phone screens so both say the same thing (NFR-3: every fact
/// is words). The lines carry their own label and padding so they line up in a monospaced font. All numbers are written
/// with the invariant culture.
/// </summary>
public static class BriefingWords
{
    /// <summary>"LOADOUT   OIL 5   SMOKE 1   CALTROPS 1   MISSILES 1   STRIKES 0".</summary>
    public static string Loadout(MissionDefinition m)
    {
        var l = m.Loadout;
        return $"LOADOUT   OIL {l.Oil}   SMOKE {l.Smoke}   CALTROPS {l.Caltrops}   MISSILES {l.Missiles}   STRIKES {l.Strikes}";
    }

    /// <summary>"ROAD      2.4 KM TO THE BOSS" (or "TO THE END" when the mission has no boss).</summary>
    public static string Road(MissionDefinition m) =>
        string.Create(CultureInfo.InvariantCulture,
            $"ROAD      {m.ApproachLength / 1000:0.0} KM TO THE {(m.Boss is null ? "END" : "BOSS")}");

    /// <summary>The whole traffic line: "TRAFFIC   LIGHT (2 CARS PER KM)".</summary>
    public static string TrafficLine(MissionDefinition m) => "TRAFFIC   " + Traffic(m.Traffic?.CarsPerKm ?? 0);

    /// <summary>The whole police line: "POLICE    HIGH   STARTING HEAT 85: PURSUIT".</summary>
    public static string PoliceLine(MissionDefinition m) => "POLICE    " + Police(m.Police);

    /// <summary>0 is NONE, up to 2 per km LIGHT, up to 5 MODERATE, above 5 HEAVY; the figure follows when above 0.</summary>
    public static string Traffic(double carsPerKm)
    {
        if (carsPerKm <= 0) return "NONE";
        string level = carsPerKm <= 2 ? "LIGHT" : carsPerKm <= 5 ? "MODERATE" : "HEAVY";
        return string.Create(CultureInfo.InvariantCulture, $"{level} ({carsPerKm:0.#} CARS PER KM)");
    }

    /// <summary>None or presence 0 is NONE, below 1 LOW, exactly 1 NORMAL, above 1 HIGH; then the starting heat when above 0.</summary>
    public static string Police(PoliceDefinition? police)
    {
        if (police is not { Presence: > 0 }) return "NONE";
        string level = police.Presence < 1 ? "LOW" : police.Presence == 1 ? "NORMAL" : "HIGH";
        if (police.StartingHeat <= 0) return level;
        return string.Create(CultureInfo.InvariantCulture,
            $"{level}   STARTING HEAT {police.StartingHeat:0}: {HeatRules.LevelName(HeatRules.LevelOf(police.StartingHeat))}");
    }

    /// <summary>The missile warning line when any phase of the boss fires missiles, otherwise null.</summary>
    public static string? MissileWarning(BossDefinition boss) =>
        boss.Phases.Any(p => p.FiresMissiles) ? "FIRES MISSILES: WATCH FOR THE MISSILE WARNING" : null;
}
