using System.Text.RegularExpressions;
using System.Text.Json;

namespace NightPursuit.Core.Session;

public sealed record StoreResult(bool Ok, string? Problem = null);

public interface IGameStore
{
    StoreResult SaveSettings(GameSettings s);
    StoreResult SaveHighScores(HighScoreTable t);
}

/// <summary>Keeps saves in memory (tests and diagnostics); never touches the disk.</summary>
public sealed class MemoryGameStore : IGameStore
{
    public bool FailSaves { get; set; }
    public int SettingsSaves { get; private set; }
    public int HighScoreSaves { get; private set; }
    public GameSettings? LastSettings { get; private set; }
    public HighScoreTable? LastHighScores { get; private set; }

    public StoreResult SaveSettings(GameSettings s)
    {
        if (FailSaves) return new StoreResult(false, "COULD NOT SAVE SETTINGS: TEST FAILURE");
        SettingsSaves++; LastSettings = s.Clone();
        return new StoreResult(true);
    }

    public StoreResult SaveHighScores(HighScoreTable t)
    {
        if (FailSaves) return new StoreResult(false, "COULD NOT SAVE HIGH SCORES: TEST FAILURE");
        HighScoreSaves++;
        var copy = new HighScoreTable();
        foreach (var e in t.Entries) copy.Add(e);
        LastHighScores = copy;
        return new StoreResult(true);
    }
}

/// <summary>settings.json and highscores.json in one folder (created on the first save).</summary>
public sealed class FileGameStore : IGameStore
{
    const string SettingsName = "settings.json", ScoresName = "highscores.json";

    readonly string _dir;
    readonly Action<string, string> _replace;
    // Files that were unreadable and could not be copied to .bad.json: never overwrite them.
    bool _settingsLocked, _scoresLocked;

    public FileGameStore(string directory) : this(directory, null) { }

    /// <summary>The second argument replaces the final temp-file move (a test seam).</summary>
    public FileGameStore(string directory, Action<string, string>? replaceFile)
    {
        _dir = directory;
        _replace = replaceFile ?? ((tmp, path) => File.Move(tmp, path, overwrite: true));
    }

    static bool IsFileProblem(Exception e) =>
        e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or ArgumentException;

    static string Reason(Exception e)
    {
        switch (e)
        {
            case UnauthorizedAccessException: return "ACCESS DENIED";
            case JsonException: return "NOT VALID JSON";
            case DirectoryNotFoundException: return "FOLDER NOT WRITABLE";
            case IOException io when (io.HResult & 0xFFFF) is 32 or 33: return "FILE IN USE";   // sharing / lock violation
        }
        var m = (e.Message ?? "").Replace("\r", " ").Replace("\n", " ");
        // Drop any path (a drive path or a rooted one), which only crowds out the cause.
        m = Regex.Replace(m, @"'?[A-Za-z]:[/\x5C][^'""]*'?|'?[/\x5C][^\s'""]+'?", "");
        m = Regex.Replace(m, @"\s+", " ").Trim();
        return m.Length > 80 ? m[..80] : m;
    }

    // ---- loading ----

    public (GameSettings Settings, string? Problem) LoadSettings()
    {
        var path = Path.Combine(_dir, SettingsName);
        var s = new GameSettings();
        if (!File.Exists(path)) return (s, null);
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            GameStoreJson.ReadSettings(doc.RootElement, s);
            return (s, null);
        }
        catch (Exception e) when (IsFileProblem(e))
        {
            bool kept = KeepBad(path);
            _settingsLocked = !kept;
            return (new GameSettings(), "SETTINGS FILE COULD NOT BE READ. USING DEFAULTS " + Bracket(kept, "settings.bad.json"));
        }
    }

    public (HighScoreTable Table, string? Problem) LoadHighScores()
    {
        var path = Path.Combine(_dir, ScoresName);
        var table = new HighScoreTable();
        if (!File.Exists(path)) return (table, null);
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            table = GameStoreJson.ReadHighScores(doc.RootElement);
            return (table, null);
        }
        catch (Exception e) when (IsFileProblem(e))
        {
            bool kept = KeepBad(path);
            _scoresLocked = !kept;
            return (new HighScoreTable(), "HIGH SCORES FILE COULD NOT BE READ. STARTING A NEW TABLE " + Bracket(kept, "highscores.bad.json"));
        }
    }

    static string Bracket(bool kept, string badName) =>
        kept ? "(OLD FILE KEPT AS " + badName + ")" : "(OLD FILE COULD NOT BE KEPT, SO IT WILL NOT BE OVERWRITTEN)";

    static bool KeepBad(string path)
    {
        try
        {
            var bad = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + ".bad.json");
            File.Copy(path, bad, overwrite: true);
            return true;
        }
        catch (Exception e) when (IsFileProblem(e)) { return false; }
    }

    // ---- saving ----

    public StoreResult SaveSettings(GameSettings s)
    {
        if (_settingsLocked) return new StoreResult(false, "COULD NOT SAVE SETTINGS: THE OLD FILE COULD NOT BE KEPT");
        try
        {
            Write(SettingsName, w =>
            {
                w.WriteStartObject();
                w.WriteNumber("version", 1);
                GameStoreJson.WriteSettingsFields(w, s);
                w.WriteEndObject();
            });
            return new StoreResult(true);
        }
        catch (Exception e) when (IsFileProblem(e)) { return new StoreResult(false, "COULD NOT SAVE SETTINGS: " + Reason(e)); }
    }

    public StoreResult SaveHighScores(HighScoreTable t)
    {
        if (_scoresLocked) return new StoreResult(false, "COULD NOT SAVE HIGH SCORES: THE OLD FILE COULD NOT BE KEPT");
        try
        {
            Write(ScoresName, w => GameStoreJson.WriteHighScores(w, t));
            return new StoreResult(true);
        }
        catch (Exception e) when (IsFileProblem(e)) { return new StoreResult(false, "COULD NOT SAVE HIGH SCORES: " + Reason(e)); }
    }

    void Write(string name, Action<Utf8JsonWriter> body)
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, name);
        var tmp = path + ".tmp";
        try
        {
            using (var fs = File.Create(tmp))
            using (var w = new Utf8JsonWriter(fs, new JsonWriterOptions { Indented = true }))
            {
                body(w);
                w.Flush();
            }
            _replace(tmp, path);
        }
        catch
        {
            try { File.Delete(tmp); } catch { }
            throw;
        }
    }
}
