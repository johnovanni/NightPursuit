using System.Windows;
using NightPursuit.App.Rendering;
using NightPursuit.Render;

namespace NightPursuit.App.Screens;

/// <summary>The screens' resources. The brushes are the HUD's own <see cref="Neon"/> brushes (as WPF brushes, through <see cref="WpfConvert"/>), so the screens and the HUD always match.</summary>
public partial class NeonStyles : ResourceDictionary
{
    /// <summary>The keys of the four text sizes (doubles at 100% in the XAML); <see cref="ScreenHost"/> scales them by the text-size setting.</summary>
    public static readonly string[] TextSizeKeys = { "TextSmall", "TextBody", "TextHeading", "TextTitle" };

    public NeonStyles()
    {
        InitializeComponent();
        this["TextAmber"] = WpfConvert.ToWpf(Neon.TextAmber);
        this["TextCyan"] = WpfConvert.ToWpf(Neon.TextCyan);
        this["TextWhite"] = WpfConvert.ToWpf(Neon.TextWhite);
        this["TextGray"] = WpfConvert.ToWpf(Neon.TextGray);
        this["TextGreen"] = WpfConvert.ToWpf(Neon.TextGreen);
        this["TextRed"] = WpfConvert.ToWpf(Neon.TextRed);
    }
}
