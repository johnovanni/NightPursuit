using NightPursuit.Core.Audio;

namespace NightPursuit.Phone.Tests;

/// <summary>
/// The phone's sound files, written by tools/phone/convert-sounds.ps1 from content: the converted effects in
/// src/NightPursuit.Web/wwwroot/sounds and the two music tracks copied to wwwroot/music.
/// </summary>
public class SoundFilesTests
{
    static string Output(params string[] parts) => Path.Combine([AppContext.BaseDirectory, .. parts]);
    static string SoundsDir => Output("web", "sounds");
    const string RunTheScript = "Run pwsh tools/phone/convert-sounds.ps1 and commit what it writes. ";

    /// <summary>sound.js loads sounds/&lt;the WAV's name&gt;.m4a for cue number (int)cue.</summary>
    static string M4aName(SoundCue c) => Path.ChangeExtension(SoundCues.FileName(c), ".m4a");

    [Fact]
    public void EveryCue_HasItsConvertedFile()
    {
        var missing = Enum.GetValues<SoundCue>()
            .Select(M4aName)
            .Where(name => !File.Exists(Path.Combine(SoundsDir, name)) || new FileInfo(Path.Combine(SoundsDir, name)).Length == 0)
            .ToList();
        Assert.True(missing.Count == 0, RunTheScript + "Missing or empty: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryConvertedFile_IsACue()
    {
        var names = Enum.GetValues<SoundCue>().Select(M4aName).ToHashSet(StringComparer.Ordinal);
        var extra = Directory.GetFiles(SoundsDir, "*.m4a").Select(Path.GetFileName).Where(n => !names.Contains(n!)).ToList();
        Assert.Empty(extra);
    }

    [Theory]
    [InlineData("theme.mp3", "Midnight_At_The_Embassy.mp3")]
    [InlineData("boss.mp3", "Cold_Coffee_Standoff.mp3")]
    public void TheMusic_IsTheContentTrack(string web, string content)
    {
        var copy = Output("web", "music", web);
        Assert.True(File.Exists(copy), RunTheScript + $"wwwroot/music/{web} is missing.");
        Assert.True(File.ReadAllBytes(Output("content", "music", content)).AsSpan().SequenceEqual(File.ReadAllBytes(copy)),
            RunTheScript + $"wwwroot/music/{web} is not content/music/{content}.");
    }
}
