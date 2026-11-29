using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Relay.Desktop.Interop;

namespace Relay.Desktop.Notch;

/// <summary>
/// Normal Mode's "intelligent screen highlighting": an info-blue rounded outline around the element
/// Relay is about to click, for about 0.7 s. A transparent, click-through, non-activating overlay
/// positioned in physical pixels (UI Automation bounds), so it never steals focus or input.
/// </summary>
internal sealed class HighlightWindow : Window
{
    private readonly Rectangle _box = new()
    {
        Stroke = new SolidColorBrush(Color.FromRgb(0x4C, 0x8D, 0xFF)),
        StrokeThickness = 3,
        RadiusX = 10,
        RadiusY = 10,
        Opacity = 0,
    };

    public HighlightWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        IsHitTestVisible = false;
        Content = _box;
        _box.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x4C, 0x8D, 0xFF), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.6 };
        SourceInitialized += (_, _) => WindowInterop.MakeClickThroughOverlay(this);
    }

    public void Flash((int Left, int Top, int Right, int Bottom) r)
    {
        const int pad = 4;
        if (!IsVisible)
        {
            Show();
        }
        WindowInterop.PlaceInPixels(this, r.Left - pad, r.Top - pad, r.Right - r.Left + 2 * pad, r.Bottom - r.Top + 2 * pad);
        var fade = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(700) };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(450))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700))));
        _box.BeginAnimation(OpacityProperty, fade);
    }
}
