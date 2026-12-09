using System.Text.Json;
using NightPursuit.Core.Missions;

namespace NightPursuit.Core.Session;

/// <summary>The JSON shape of settings and high scores, shared by the Windows file store and the phone's browser store.</summary>
public static class GameStoreJson
{
    static readonly string[] SchemeNames = { "RampPedal", "SpeedLever" };

    /// <summary>Copies every valid field into <paramref name="into"/>; unknown or bad values are ignored.</summary>
    /// <exception cref="JsonException">The root is not an object.</exception>
    public static void ReadSettings(JsonElement root, GameSettings into)
    {
        var s = into;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("not an object");
        if (root.TryGetProperty("throttleScheme", out var th))
        {
            if (th.ValueKind == JsonValueKind.String)
            {
                int i = Array.IndexOf(SchemeNames, th.GetString());
                if (i >= 0) s.SchemeIndex = i;
            }
            else if (th.ValueKind == JsonValueKind.Number && th.TryGetInt32(out int n) && (n == 0 || n == 1)) s.SchemeIndex = n;
        }
        if (root.TryGetProperty("lighterSteering", out var ls) && (ls.ValueKind == JsonValueKind.True || ls.ValueKind == JsonValueKind.False))
            s.LighterSteering = ls.GetBoolean();
        if (root.TryGetProperty("screenShake", out var sh) && (sh.ValueKind == JsonValueKind.True || sh.ValueKind == JsonValueKind.False))
            s.ScreenShake = sh.GetBoolean();
        if (root.TryGetProperty("textSize", out var ts) && ts.ValueKind == JsonValueKind.String)
        {
            var text = ts.GetString();
            foreach (var size in Enum.GetValues<TextSize>())
                if (size.ToString() == text) s.TextSize = size;
        }
        if (root.TryGetProperty("soundOn", out var so) && (so.ValueKind == JsonValueKind.True || so.ValueKind == JsonValueKind.False))
            s.SoundOn = so.GetBoolean();
        if (root.TryGetProperty("musicVolume", out var mv) && ReadVolume(mv) is int music) s.MusicVolume = music;
        if (root.TryGetProperty("effectsVolume", out var ev) && ReadVolume(ev) is int effects) s.EffectsVolume = effects;
        if (root.TryGetProperty("lastInitials", out var li) && li.ValueKind == JsonValueKind.String
            && CleanInitials(li.GetString()) is { } ini)
            s.LastInitials = ini;
    }

    /// <exception cref="JsonException">There is no <c>scores</c> array.</exception>
    public static HighScoreTable ReadHighScores(JsonElement root)
    {
        var table = new HighScoreTable();
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("scores", out var scores) || scores.ValueKind != JsonValueKind.Array)
            throw new JsonException("no scores list");
        foreach (var el in scores.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object) continue;
            if (!el.TryGetProperty("initials", out var i) || i.ValueKind != JsonValueKind.String) continue;
            var ini = CleanInitials(i.GetString());
            if (ini is null) continue;
            if (!el.TryGetProperty("score", out var sc) || sc.ValueKind != JsonValueKind.Number || !sc.TryGetInt32(out int score) || score < 0) continue;
            if (!el.TryGetProperty("missionReached", out var mr) || mr.ValueKind != JsonValueKind.Number
                || !mr.TryGetInt32(out int mission) || mission < 1 || mission > Campaign.MissionIds.Length) continue;
            bool finished = el.TryGetProperty("finished", out var f) && f.ValueKind == JsonValueKind.True;
            table.Add(new HighScoreEntry(ini, score, mission, finished));
        }
        return table;
    }

    /// <summary>The fields after <c>"version"</c>, so a caller can append its own before ending the object.</summary>
    public static void WriteSettingsFields(Utf8JsonWriter w, GameSettings s)
    {
        w.WriteString("throttleScheme", SchemeNames[Math.Clamp(s.SchemeIndex, 0, 1)]);
        w.WriteBoolean("lighterSteering", s.LighterSteering);
        w.WriteBoolean("screenShake", s.ScreenShake);
        w.WriteString("textSize", s.TextSize.ToString());
        w.WriteBoolean("soundOn", s.SoundOn);
        w.WriteNumber("musicVolume", Math.Clamp(s.MusicVolume, 0, 10));
        w.WriteNumber("effectsVolume", Math.Clamp(s.EffectsVolume, 0, 10));
        w.WriteString("lastInitials", s.LastInitials);
    }

    /// <summary>The whole high-scores object, version 1.</summary>
    public static void WriteHighScores(Utf8JsonWriter w, HighScoreTable t)
    {
        w.WriteStartObject();
        w.WriteNumber("version", 1);
        w.WriteStartArray("scores");
        foreach (var e in t.Entries)
        {
            w.WriteStartObject();
            w.WriteString("initials", e.Initials);
            w.WriteNumber("score", e.Score);
            w.WriteNumber("missionReached", e.MissionReached);
            w.WriteBoolean("finished", e.Finished);
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    // A volume is a JSON number, clamped to 0-10; anything else is ignored.
    static int? ReadVolume(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Number) return null;
        if (el.TryGetInt32(out int n)) return Math.Clamp(n, 0, 10);
        return el.TryGetDouble(out double d) ? (int)Math.Clamp(Math.Round(d), 0, 10) : null;
    }

    static string? CleanInitials(string? s)
    {
        if (s is null || s.Length != 3) return null;
        s = s.ToUpperInvariant();
        foreach (char c in s) if (c < 'A' || c > 'Z') return null;
        return s;
    }
}
