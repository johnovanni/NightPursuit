using System.Text;
using System.Text.Json;
using NightPursuit.Core.Missions;
using NightPursuit.Core.Session;
using NightPursuit.Core.Simulation;

namespace NightPursuit.Phone;

/// <summary>Where the phone keeps its text (the web app backs this with the browser's localStorage).</summary>
public interface IPhoneStore
{
    /// <summary>False when the browser refuses storage altogether (some private windows).</summary>
    bool Available { get; }
    string? Read(string key);
    /// <summary>False if the value could not be kept (storage full or refused).</summary>
    bool Write(string key, string value);
    void Remove(string key);
}

/// <summary>An in-memory store for tests.</summary>
public sealed class MemoryPhoneStore : IPhoneStore
{
    public Dictionary<string, string> Values { get; } = new();
    public bool FailWrites { get; set; }
    public bool Available { get; set; } = true;

    public string? Read(string key) => Values.TryGetValue(key, out var v) ? v : null;

    public bool Write(string key, string value)
    {
        if (FailWrites) return false;
        Values[key] = value;
        return true;
    }

    public void Remove(string key) => Values.Remove(key);
}

/// <summary>Settings, high scores and the saved game as JSON in an <see cref="IPhoneStore"/>.</summary>
public sealed class PhoneStorage(IPhoneStore store)
{
    public const string SettingsKey = "nightpursuit.settings", ScoresKey = "nightpursuit.highscores", GameKey = "nightpursuit.game";
    public const string UnavailableNotice = "SCORES AND SETTINGS CANNOT BE SAVED IN THIS BROWSER WINDOW.";

    /// <summary>False when the browser refuses storage altogether (the flow then says <see cref="UnavailableNotice"/> once).</summary>
    public bool Available => store.Available;

    /// <summary>
    /// Unreadable settings or scores are replaced by defaults or a new table with a notice; the bad text is left in
    /// place until the next save overwrites it. An unreadable saved game is removed.
    /// </summary>
    public (PhoneSettings Settings, string? Problem) LoadSettings()
    {
        var text = store.Read(SettingsKey);
        var s = PhoneSettings.Defaults();
        if (text is null) return (s, null);
        try
        {
            using var doc = JsonDocument.Parse(text);
            GameStoreJson.ReadSettings(doc.RootElement, s.Game);
            var root = doc.RootElement;
            if (Step(root, "steeringStep") is int st) s.SteeringStep = st;
            if (Step(root, "pedalStep") is int pd) s.PedalStep = pd;
            return (s, null);
        }
        catch (JsonException)
        {
            return (PhoneSettings.Defaults(), "SETTINGS COULD NOT BE READ. USING DEFAULTS");
        }
    }

    public (HighScoreTable Table, string? Problem) LoadHighScores()
    {
        var text = store.Read(ScoresKey);
        if (text is null) return (new HighScoreTable(), null);
        try
        {
            using var doc = JsonDocument.Parse(text);
            return (GameStoreJson.ReadHighScores(doc.RootElement), null);
        }
        catch (JsonException)
        {
            return (new HighScoreTable(), "HIGH SCORES COULD NOT BE READ. STARTING A NEW TABLE");
        }
    }

    public (SavedGame? Game, string? Problem) LoadGame()
    {
        var text = store.Read(GameKey);
        if (text is null) return (null, null);
        var game = Parse(text);
        if (game is null)
        {
            store.Remove(GameKey);
            return (null, "THE SAVED GAME COULD NOT BE READ");
        }
        return (game, null);
    }

    public string? SaveSettings(PhoneSettings s) => Save(SettingsKey, Json(w =>
    {
        w.WriteStartObject();
        w.WriteNumber("version", 1);
        GameStoreJson.WriteSettingsFields(w, s.Game);
        w.WriteNumber("steeringStep", Math.Clamp(s.SteeringStep, TiltSteps.Min, TiltSteps.Max));
        w.WriteNumber("pedalStep", Math.Clamp(s.PedalStep, TiltSteps.Min, TiltSteps.Max));
        w.WriteEndObject();
    }), "COULD NOT SAVE SETTINGS: THE PHONE'S STORAGE IS FULL");

    public string? SaveHighScores(HighScoreTable t) =>
        Save(ScoresKey, Json(w => GameStoreJson.WriteHighScores(w, t)), "COULD NOT SAVE HIGH SCORES: THE PHONE'S STORAGE IS FULL");

    public string? SaveGame(SavedGame g) => Save(GameKey, Json(w =>
    {
        w.WriteStartObject();
        w.WriteNumber("version", 1);
        switch (g)
        {
            case SavedCampaign c:
                w.WriteNumber("missionIndex", c.MissionIndex);
                w.WriteNumber("score", c.Score);
                w.WriteNumber("spareCars", c.SpareCars);
                break;
            case PendingScore p:
                w.WriteStartObject("pendingScore");
                w.WriteNumber("score", p.Score);
                w.WriteNumber("missionReached", p.MissionReached);
                w.WriteBoolean("finished", p.Finished);
                w.WriteEndObject();
                break;
        }
        w.WriteEndObject();
    }), "COULD NOT SAVE THE GAME: THE PHONE'S STORAGE IS FULL");

    public void ClearGame() => store.Remove(GameKey);

    // A store that is unavailable is reported once by the flow (UnavailableNotice), not on every save.
    string? Save(string key, string json, string notice) => !store.Available || store.Write(key, json) ? null : notice;

    static string Json(Action<Utf8JsonWriter> write)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) write(w);
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    static int? Step(JsonElement root, string name) =>
        root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int n)
            && n >= TiltSteps.Min && n <= TiltSteps.Max ? n : null;

    static SavedGame? Parse(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (Int(root, "version") != 1) return null;
            if (root.TryGetProperty("pendingScore", out var p))
            {
                if (p.ValueKind != JsonValueKind.Object) return null;
                if (Int(p, "score") is not int score || score <= 0) return null;
                if (Int(p, "missionReached") is not int reached || reached < 1 || reached > Campaign.MissionIds.Length) return null;
                bool finished = p.TryGetProperty("finished", out var f) && f.ValueKind == JsonValueKind.True;
                return new PendingScore(score, reached, finished);
            }
            if (Int(root, "missionIndex") is int m && m >= 0 && m < Campaign.MissionIds.Length
                && Int(root, "score") is int sc && sc >= 0
                && Int(root, "spareCars") is int cars && cars >= 0 && cars <= ExtraCars.MaxSpare)
                return new SavedCampaign(m, sc, cars);
            return null;
        }
        catch (JsonException) { return null; }
    }

    static int? Int(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int n) ? n : null;
}
