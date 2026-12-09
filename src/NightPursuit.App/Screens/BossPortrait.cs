using System.Windows;
using System.Windows.Media;
using NightPursuit.App.Rendering;
using NightPursuit.Core.Missions;
using NightPursuit.Render;
using NightPursuit.Render.Drawing;

namespace NightPursuit.App.Screens;

/// <summary>
/// A boss seen from behind, about 300x180, for the briefing: the same outline tables (<see cref="BossShapes"/>) and the same
/// line-art pens as the boss in play, in the boss colour. Open outlines with gaps and no line along the base. What shows the
/// look is the shape (two fins, four fins, a raised cabin), not the colour. It draws through the same WPF adapter as the play view.
/// </summary>
public sealed class BossPortrait : FrameworkElement
{
    public const double PortraitWidth = BossPortraitArt.Width, PortraitHeight = BossPortraitArt.Height;

    BossLook _look;
    string _name = "";

    public BossPortrait()
    {
        Width = PortraitWidth;
        Height = PortraitHeight;
        Focusable = false;
        IsHitTestVisible = false;
    }

    public BossLook Look
    {
        get => _look;
        set { if (_look == value) return; _look = value; InvalidateVisual(); }
    }

    /// <summary>The boss's name, for screen readers (the screen prints it beside the picture).</summary>
    public new string Name
    {
        get => _name;
        set
        {
            _name = value;
            System.Windows.Automation.AutomationProperties.SetName(this, "Portrait of " + value);
        }
    }

    protected override void OnRender(System.Windows.Media.DrawingContext drawingContext)
    {
        var dc = new WpfDrawingContext(drawingContext, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        BossPortraitArt.Draw(dc, _look);
    }
}
