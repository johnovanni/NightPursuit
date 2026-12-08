using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using NightPursuit.Render;

namespace NightPursuit.App.Rendering;

/// <summary>
/// The play view on Windows: each frame <see cref="FrameRenderer"/> draws it through a <see cref="WpfDrawingContext"/>, from
/// <see cref="State"/>, which the game loop fills every frame.
/// </summary>
public sealed class GameView : FrameworkElement
{
    readonly FrameRenderer _renderer = new();

#if DEBUG
    readonly Stopwatch _frameClock = Stopwatch.StartNew();
    double _lastFrame, _fps = 60;
#endif

    /// <summary>What the next frame is drawn from: the run, its effects, the help and sound marks and the settings that change the look.</summary>
    public FrameState State { get; } = new();

    /// <summary>Milliseconds the latest <see cref="OnRender"/> spent recording its draw calls (read by the --perf diagnostic).</summary>
    public double LastRenderMilliseconds { get; private set; }

    /// <summary>How many times OnRender has run (the diagnostics check that every frame was really redrawn).</summary>
    public int RenderCount { get; private set; }

    protected override void OnRender(DrawingContext dc)
    {
        RenderCount++;
        long start = Stopwatch.GetTimestamp();
        double w = ActualWidth, h = ActualHeight, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var surface = new WpfDrawingContext(dc, dpi);
        _renderer.Draw(surface, w, h, dpi, State);
#if DEBUG
        if (State.Run is not null && w >= 50 && h >= 50)
        {
            var layout = _renderer.Layout;
            double now = _frameClock.Elapsed.TotalSeconds, frame = now - _lastFrame;
            _lastFrame = now;
            if (frame > 0 && frame < 1) _fps = _fps * 0.95 + 0.05 / frame;
            layout.Text(surface, $"{_fps:0} FPS", 16 * layout.K, h - 24 * layout.K, 13, Neon.TextGray, scaled: false);
        }
#endif
        LastRenderMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
}
