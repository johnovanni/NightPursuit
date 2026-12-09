using System.Text;
using System.Text.Json;

namespace NightPursuit.Phone;

/// <summary>A line of words on a menu screen. <paramref name="Color"/> is "amber", "cyan", "white", "gray", "green" or "red".</summary>
public sealed record ScreenLine(string Text, string Color = "white", bool Bold = false);

/// <summary>
/// A button: the page sends <paramref name="Id"/> back to <see cref="PhoneFlow.Tap"/>. A big button is the screen's main
/// one (large and green). <paramref name="Note"/> is a small line shown under the button.
/// </summary>
public sealed record ScreenButton(string Id, string Text, bool Big = false, bool Enabled = true, string? Note = null);

/// <summary>
/// A settings row. <paramref name="Kind"/> "toggle" has one button whose id is the row's; "step" has the buttons
/// "<c>id</c>:-" and "<c>id</c>:+". <paramref name="Line"/> is an extra line under the row, or null.
/// </summary>
public sealed record SettingRow(string Id, string Label, string Value, string? Line, bool Dim, string Kind);

/// <summary>
/// What the page shows for the current screen (§6.2), built by <see cref="PhoneScreens"/>. The title is drawn amber. The
/// briefing's columns are plain lines: <see cref="Left"/> is MISSION n OF 6 (cyan), the briefing text, the LOADOUT, ROAD,
/// TRAFFIC and POLICE lines, then SCORE and SPARE CARS (cyan); <see cref="Right"/> is the BOSS line (white, bold), the
/// phases (white) and the missile warning (amber), as Windows' briefing, or the NO BOSS line (white, bold).
/// </summary>
public sealed class ScreenModel
{
    /// <summary>The screen's name: "title", "newGameCheck", "briefing", "hold", "play", "pause", "quitCheck", "result",
    /// "initials", "highScores" or "settings".</summary>
    public string Screen { get; init; } = "";
    public string? Title { get; init; }
    public List<ScreenLine> Lines { get; } = [];
    public List<ScreenButton> Buttons { get; } = [];
    /// <summary>A problem to show in amber (storage, a bad test link), or null.</summary>
    public string? Notice { get; init; }
    /// <summary>Small gray words at the bottom (the title's build version), or null.</summary>
    public string? Footer { get; init; }

    // ---- briefing ----
    /// <summary>The boss's look (<c>(int)BossLook</c>) for the page to draw its portrait, or null with no boss.</summary>
    public int? PortraitLook { get; init; }
    public string[] Left { get; init; } = [];
    public string[] Right { get; init; } = [];

    // ---- initials ----
    public string Letters { get; init; } = "";
    public int Cursor { get; init; }

    // ---- settings ----
    public List<SettingRow> Settings { get; } = [];

    /// <summary>The model as JSON with camelCase names, written by hand (the trimmed web build has no reflection JSON).</summary>
    public string ToJson()
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("screen", Screen);
            w.WriteString("title", Title);
            w.WriteStartArray("lines");
            foreach (var l in Lines)
            {
                w.WriteStartObject();
                w.WriteString("text", l.Text);
                w.WriteString("color", l.Color);
                w.WriteBoolean("bold", l.Bold);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("buttons");
            foreach (var b in Buttons)
            {
                w.WriteStartObject();
                w.WriteString("id", b.Id);
                w.WriteString("text", b.Text);
                w.WriteBoolean("big", b.Big);
                w.WriteBoolean("enabled", b.Enabled);
                w.WriteString("note", b.Note);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteString("notice", Notice);
            w.WriteString("footer", Footer);
            if (PortraitLook is int look) w.WriteNumber("portraitLook", look);
            else w.WriteNull("portraitLook");
            Strings(w, "left", Left);
            Strings(w, "right", Right);
            w.WriteString("letters", Letters);
            w.WriteNumber("cursor", Cursor);
            w.WriteStartArray("settings");
            foreach (var r in Settings)
            {
                w.WriteStartObject();
                w.WriteString("id", r.Id);
                w.WriteString("label", r.Label);
                w.WriteString("value", r.Value);
                w.WriteString("line", r.Line);
                w.WriteBoolean("dim", r.Dim);
                w.WriteString("kind", r.Kind);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    static void Strings(Utf8JsonWriter w, string name, string[] values)
    {
        w.WriteStartArray(name);
        foreach (var v in values) w.WriteStringValue(v);
        w.WriteEndArray();
    }
}
