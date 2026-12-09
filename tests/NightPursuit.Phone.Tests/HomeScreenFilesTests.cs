using System.Buffers.Binary;
using System.Text.Json;

namespace NightPursuit.Phone.Tests;

/// <summary>
/// The installed app (§6.7): the icons written by tools/phone/make-icons.ps1, the web app manifest, index.html's links to
/// them, and the Pages workflow's triggers. (The service worker itself is checked in the browser: Task 11's report.)
/// </summary>
public class HomeScreenFilesTests
{
    static string Output(params string[] parts) => Path.Combine([AppContext.BaseDirectory, .. parts]);
    const string RunTheScript = "Run pwsh tools/phone/make-icons.ps1 and commit what it writes. ";

    /// <summary>A PNG's width and height, from its IHDR chunk (bytes 16-23).</summary>
    static (int W, int H) PngSize(string path)
    {
        var b = File.ReadAllBytes(path);
        Assert.True(b.Length > 24 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G', $"{path} is not a PNG.");
        return (BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(20)));
    }

    [Theory]
    [InlineData(180)]
    [InlineData(192)]
    [InlineData(512)]
    public void EachIcon_IsItsSize(int size)
    {
        var path = Output("web", "icons", $"icon-{size}.png");
        Assert.True(File.Exists(path), RunTheScript + $"icons/icon-{size}.png is missing.");
        Assert.Equal((size, size), PngSize(path));
    }

    [Fact]
    public void Manifest_IsSection67s()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Output("web", "manifest.webmanifest")));
        var m = doc.RootElement;
        Assert.Equal("Night Pursuit", m.GetProperty("name").GetString());
        Assert.Equal("Night Pursuit", m.GetProperty("short_name").GetString());
        Assert.Equal("fullscreen", m.GetProperty("display").GetString());
        Assert.Equal("landscape", m.GetProperty("orientation").GetString());
        Assert.Equal("#000000", m.GetProperty("background_color").GetString());
        Assert.Equal("#000000", m.GetProperty("theme_color").GetString());
        // Relative to the manifest, so the app's address is right under /NightPursuit/ on GitHub Pages.
        Assert.Equal("./", m.GetProperty("start_url").GetString());
        Assert.Equal("./", m.GetProperty("scope").GetString());

        var icons = m.GetProperty("icons").EnumerateArray().ToList();
        Assert.Equal(["180x180", "192x192", "512x512"], icons.Select(i => i.GetProperty("sizes").GetString()));
        foreach (var icon in icons)
        {
            var src = icon.GetProperty("src").GetString()!;
            Assert.Equal("image/png", icon.GetProperty("type").GetString());
            var path = Output(["web", .. src.Split('/')]);
            Assert.True(File.Exists(path), $"The manifest's {src} is missing.");
            var (w, h) = PngSize(path);
            Assert.Equal(icon.GetProperty("sizes").GetString(), $"{w}x{h}");
        }
    }

    [Fact]
    public void IndexHtml_LinksTheManifestAndTheTouchIcon()
    {
        var html = File.ReadAllText(Output("web", "index.html"));
        Assert.Contains("<link rel=\"manifest\" href=\"manifest.webmanifest\" />", html);
        Assert.Contains("<link rel=\"apple-touch-icon\" sizes=\"180x180\" href=\"icons/icon-180.png\" />", html);
        // The Pages workflow's sed rewrites exactly this tag; the relative links above then resolve under /NightPursuit/.
        Assert.Contains("<base href=\"/\" />", html);
    }

    [Fact]
    public void PagesWorkflow_RunsOnSoundAndMusicChanges_AndKeepsTheBaseRewrite()
    {
        var yml = File.ReadAllText(Output("workflows", "pages.yml"));
        Assert.Contains("- 'content/sounds/**'", yml);
        Assert.Contains("- 'content/music/**'", yml);
        Assert.Contains("sed -i 's|<base href=\"/\" />|<base href=\"/NightPursuit/\" />|' publish/wwwroot/index.html", yml);
        Assert.Contains("touch publish/wwwroot/.nojekyll", yml);
    }
}
