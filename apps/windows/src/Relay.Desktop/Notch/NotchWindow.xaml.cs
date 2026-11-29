using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Relay.Desktop.Interop;
using Relay.Desktop.Motion;
using Relay.Engine;
using Relay.Engine.Data;
using Relay.Engine.Hosting;

namespace Relay.Desktop.Notch;

/// <summary>
/// Relay's always-on-top island. It shows only real state from the engine: listening (with the real
/// microphone level), the step being worked on, a yes/no question, and finished tasks dropping out
/// underneath. Motion follows apple-design: critically damped springs, interruptible, enter and
/// exit along the same path, and a cross-fade instead of travel when Windows animations are off.
/// </summary>
public partial class NotchWindow : Window
{
    private enum Shape { Starting, Off, Listening, Working, Asking, Unavailable }

    private static readonly Dictionary<Shape, Size> Sizes = new()
    {
        [Shape.Starting] = new(150, 30),
        [Shape.Off] = new(112, 30),
        [Shape.Listening] = new(236, 36),
        [Shape.Working] = new(440, 64),
        [Shape.Asking] = new(460, 118),
        [Shape.Unavailable] = new(300, 30),
    };

    private const int BarCount = 7;
    private static readonly TimeSpan ToastLife = TimeSpan.FromSeconds(4.5);

    private readonly SpringDriver _driver = new() { ReducedMotion = !SystemParameters.ClientAreaAnimation };
    private readonly Spring _width;
    private readonly Spring _height;
    private readonly Spring _fill;
    private readonly List<Spring> _bars = [];
    private RelayHost? _host;
    private Shape _shape = Shape.Starting;
    private bool _listening;
    private bool _busy;
    private string? _question;
    private int _stepTotal;
    private string _lastHeard = string.Empty;
    private Storyboard? _shimmer;

    public NotchWindow()
    {
        InitializeComponent();
        Mark.Data = WindowInterop.LoadOutline("relay-mark.pathdata.txt", nonZero: false);
        _width = _driver.Add(new Spring(112, response: 0.32), v => Pill.Width = v);
        _height = _driver.Add(new Spring(30, response: 0.32), v =>
        {
            Pill.Height = v;
            Pill.CornerRadius = new CornerRadius(Math.Min(v / 2, 24));
        });
        _fill = _driver.Add(new Spring(0, response: 0.4), v => Fill.Width = Math.Max(0, v * Track.ActualWidth));
        for (int i = 0; i < BarCount; i++)
        {
            var bar = new Rectangle { Width = 2.5, Height = 3, RadiusX = 1.25, RadiusY = 1.25, Margin = new Thickness(1.5, 0, 1.5, 0), Fill = (Brush)FindResource("NotchInk") };
            Bars.Children.Add(bar);
            _bars.Add(_driver.Add(new Spring(3, response: 0.12), v => bar.Height = v));
        }
        SourceInitialized += (_, _) => WindowInterop.MakeNonActivatingOverlay(this);
        Pill.Invoked += (_, _) => OnPillActivated();
        Loaded += (_, _) => PlaceAtTop();
        SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemParameters.WorkArea))
            {
                PlaceAtTop();
            }
        };
        Apply(Shape.Starting, "Starting Relay…");
    }

    /// <summary>Connect to the engine once it has started.</summary>
    public void Bind(RelayHost host)
    {
        _host = host;
        // NVDA / Narrator speak Relay's words when the user prefers (UIA notification from the island).
        host.Announce += text => Dispatcher.BeginInvoke(() =>
            System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(Pill)?.RaiseNotificationEvent(
                System.Windows.Automation.AutomationNotificationKind.Other,
                System.Windows.Automation.AutomationNotificationProcessing.ImportantMostRecent, text, "relay-speech"));
        // Normal Mode: outline the element Relay is about to click.
        var highlight = new HighlightWindow();
        host.Highlight += r => Dispatcher.BeginInvoke(() => highlight.Flash(r));
        host.ListeningChanged += on => Ui(() => { _listening = on; Refresh(); });
        host.BusyChanged += busy => Ui(() => OnBusy(busy));
        host.Heard += text => Ui(() => _lastHeard = text);
        host.StepStarted += (i, n, d) => Ui(() => OnStep(i, n, d));
        host.StepRecorded += r => Ui(() => OnStepDone(r));
        host.Asking += q => Ui(() => { _question = q; Refresh(); });
        host.AudioLevel += level => Ui(() => OnLevel(level));
        Refresh();
    }

    private void Ui(Action a) => Dispatcher.BeginInvoke(a, DispatcherPriority.Render);

    private void PlaceAtTop()
    {
        Rect area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top;
    }

    // ---------------------------------------------------------------- state

    private void Refresh()
    {
        if (_host is null)
        {
            return;
        }
        if (_question is not null)
        {
            AskText.Text = _question;
            Apply(Shape.Asking, null);
            Announce(_question, assertive: true);
        }
        else if (_busy)
        {
            Apply(Shape.Working, null);
        }
        else if (!_host.HotkeyAvailable)
        {
            Apply(Shape.Unavailable, "Ctrl+Alt+Space is taken by another app");
        }
        else if (_listening)
        {
            Apply(Shape.Listening, "Listening");
        }
        else
        {
            Apply(Shape.Off, string.Empty);
        }
    }

    private void Apply(Shape shape, string? idleText)
    {
        bool changed = shape != _shape;
        _shape = shape;
        if (changed)
        {
            Snapshot(shape.ToString().ToLowerInvariant());
        }
        Size size = Sizes[shape];
        _width.Target = size.Width;
        _height.Target = size.Height;
        _driver.Kick();

        bool idle = shape is Shape.Starting or Shape.Off or Shape.Listening or Shape.Unavailable;
        if (idleText is not null)
        {
            IdleText.Text = idleText;
        }
        Bars.Opacity = shape == Shape.Listening ? 1 : 0;
        Dot.Opacity = shape == Shape.Listening ? 0 : 1;
        Dot.Fill = (Brush)FindResource(_listening ? "Info" : "NotchInkDim");
        if (changed)
        {
            Fade(IdlePanel, idle);
            Fade(WorkPanel, shape == Shape.Working);
            Fade(AskPanel, shape == Shape.Asking);
        }
        string spoken = shape switch
        {
            Shape.Off => "Relay: listening off. Press Control Alt Space to start.",
            Shape.Listening => "Relay: listening.",
            Shape.Unavailable => "Relay: the shortcut Control Alt Space is used by another app.",
            _ => "Relay",
        };
        AutomationProperties.SetName(Pill, spoken);
    }

    /// <summary>Content swaps cross-fade (150 ms ease-out) while the island morphs underneath.</summary>
    private void Fade(UIElement panel, bool show)
    {
        panel.IsHitTestVisible = show;
        var anim = new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(show ? 160 : 90))
        {
            BeginTime = show ? TimeSpan.FromMilliseconds(60) : TimeSpan.Zero, // let the shape start moving first
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        panel.BeginAnimation(OpacityProperty, anim);
    }

    private void OnBusy(bool busy)
    {
        if (busy)
        {
            _busy = true;
            _stepTotal = 0;
            WorkTitle.Text = _lastHeard.Length > 0 ? $"“{_lastHeard}”" : "Understanding";
            WorkMeta.Text = string.Empty;
            _fill.Target = 0;
            _fill.Snap();
            Fill.Width = 0;
            StartShimmer(0, 1);
            Refresh();
            return;
        }
        StopShimmer();
        // Hold the finished bar for a beat so the result is readable, then settle.
        var hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(_stepTotal > 0 ? 650 : 250) };
        hold.Tick += (_, _) =>
        {
            hold.Stop();
            _busy = false;
            Refresh();
        };
        hold.Start();
    }

    private void OnStep(int index, int total, string description)
    {
        _stepTotal = total;
        WorkTitle.Text = description;
        WorkMeta.Text = total > 1 ? $"{index + 1}/{total}" : string.Empty;
        _fill.Target = (double)index / total;
        _driver.Kick();
        StartShimmer(index, total);
        Announce(description, assertive: false);
        Snapshot($"step{index + 1}of{total}");
    }

    private void OnStepDone(StepReport report)
    {
        if (_stepTotal > 0)
        {
            int done = (int)Math.Round(_fill.Target * _stepTotal) + 1;
            _fill.Target = Math.Min(1, (double)done / _stepTotal);
            _driver.Kick();
        }
        ShowToast(report);
    }

    private void OnLevel(float level)
    {
        // Each bar takes the newest level and passes its value along, so the meter scrolls with the voice.
        for (int i = 0; i < _bars.Count - 1; i++)
        {
            _bars[i].Target = _bars[i + 1].Target;
        }
        _bars[^1].Target = 3 + Math.Clamp(level, 0, 1) * 15;
        _driver.Kick();
    }

    // ---------------------------------------------------------------- progress sweep

    /// <summary>
    /// A soft light sweeps across the segment of the step in progress — it says "working on this
    /// step", never a percentage. Linear and constant, as progress motion should be.
    /// </summary>
    private void StartShimmer(int index, int total)
    {
        StopShimmer();
        if (_driver.ReducedMotion)
        {
            return;
        }
        Dispatcher.BeginInvoke(() =>
        {
            double width = Track.ActualWidth;
            if (width <= 0)
            {
                return;
            }
            double segment = width / Math.Max(1, total);
            Canvas.SetLeft(ShimmerHost, 0);
            ShimmerHost.Margin = new Thickness(segment * index, 0, 0, 0);
            ShimmerHost.Width = segment;
            ShimmerHost.Height = 3;
            var sweep = new DoubleAnimation(-60, segment, TimeSpan.FromSeconds(Math.Clamp(segment / 220, 0.7, 1.4)))
            {
                RepeatBehavior = RepeatBehavior.Forever,
            };
            Storyboard.SetTarget(sweep, Shimmer);
            Storyboard.SetTargetProperty(sweep, new PropertyPath("RenderTransform.X"));
            _shimmer = new Storyboard { Children = { sweep } };
            _shimmer.Begin(this, isControllable: true);
            Shimmer.Opacity = 1;
        }, DispatcherPriority.Loaded);
    }

    private void StopShimmer()
    {
        _shimmer?.Stop(this);
        _shimmer = null;
        Shimmer.Opacity = 0;
    }

    // ---------------------------------------------------------------- toasts

    private void ShowToast(StepReport report)
    {
        Brush tone = (Brush)FindResource(report.Outcome switch
        {
            Outcome.Completed => "Success",
            Outcome.Failed => "Danger",
            Outcome.Pending or Outcome.Unverified => "Warning",
            _ => "NotchInkDim",
        });
        (string glyph, string state) = report.Outcome switch
        {
            Outcome.Completed => ("✓", "done"),
            Outcome.Failed => ("!", "failed"),
            Outcome.Cancelled => ("−", "not done"),
            _ => ("◌", "not confirmed"),
        };
        var card = new Border
        {
            Background = (Brush)FindResource("Notch"),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(14, 12, 18, 12),
            Margin = new Thickness(0, 0, 0, 6),
            Opacity = 0,
            RenderTransformOrigin = new Point(0.5, 0),
            RenderTransform = new TransformGroup { Children = { new ScaleTransform(0.96, 0.96), new TranslateTransform(0, -14) } },
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var badge = new Grid { Width = 30, Height = 30, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top };
        badge.Children.Add(new Ellipse { Stroke = tone, StrokeThickness = 1.5 });
        badge.Children.Add(new TextBlock
        {
            Text = glyph, Foreground = tone, FontSize = 14, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        });
        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = report.Description, FontFamily = (FontFamily)FindResource("Sans"), FontSize = 15, FontWeight = FontWeights.Medium,
            Foreground = (Brush)FindResource("NotchInk"), TextTrimming = TextTrimming.CharacterEllipsis,
        });
        text.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(report.Spoken) ? state : report.Spoken,
            FontFamily = (FontFamily)FindResource("Sans"), FontSize = 13, Foreground = (Brush)FindResource("NotchInkDim"),
            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0),
        });
        Grid.SetColumn(text, 1);
        grid.Children.Add(badge);
        grid.Children.Add(text);
        card.Child = grid;
        AutomationProperties.SetName(card, $"{report.Description}: {state}. {report.Spoken}");

        Toasts.Children.Insert(0, card);
        while (Toasts.Children.Count > 3)
        {
            Toasts.Children.RemoveAt(Toasts.Children.Count - 1);
        }

        var scale = (ScaleTransform)((TransformGroup)card.RenderTransform).Children[0];
        var move = (TranslateTransform)((TransformGroup)card.RenderTransform).Children[1];
        var enter = new SpringDriver { ReducedMotion = _driver.ReducedMotion };
        var y = enter.Add(new Spring(-14, response: 0.38), v => move.Y = v);
        var s = enter.Add(new Spring(0.96, response: 0.38), v => { scale.ScaleX = v; scale.ScaleY = v; });
        var o = enter.Add(new Spring(0, response: 0.25), v => card.Opacity = Math.Clamp(v, 0, 1));
        y.Target = 0;
        s.Target = 1;
        o.Target = 1;
        enter.Kick();

        // Auto-dismiss, paused while the pointer rests on the card (so it can be read).
        var life = new DispatcherTimer { Interval = ToastLife };
        life.Tick += (_, _) =>
        {
            life.Stop();
            y.Target = -14; // leave along the path it arrived on
            s.Target = 0.96;
            o.Target = 0;
            enter.Kick();
            var remove = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(_driver.ReducedMotion ? 0 : 420) };
            remove.Tick += (_, _) => { remove.Stop(); Toasts.Children.Remove(card); };
            remove.Start();
        };
        card.MouseEnter += (_, _) => life.Stop();
        card.MouseLeave += (_, _) => life.Start();
        life.Start();

        Announce($"{report.Description}, {state}.", assertive: report.Outcome == Outcome.Failed);
        Snapshot("toast");
    }

    // ---------------------------------------------------------------- input

    private void OnPillClick(object sender, MouseButtonEventArgs e) => OnPillActivated();

    /// <summary>Click or UI Automation Invoke: toggle listening, or stop the current request.</summary>
    private void OnPillActivated()
    {
        if (_shape is Shape.Off or Shape.Listening)
        {
            _host?.ToggleListening();
        }
        else if (_shape == Shape.Working)
        {
            _host?.Interrupt();
        }
    }

    private void OnYes(object sender, RoutedEventArgs e) => _host?.Answer(true);

    private void OnNo(object sender, RoutedEventArgs e) => _host?.Answer(false);

    // ---------------------------------------------------------------- test snapshots

    private static readonly string? SnapshotDir = Environment.GetEnvironmentVariable("RELAY_SNAPSHOT_DIR");
    private int _snapshot;

    /// <summary>
    /// Test-only: when RELAY_SNAPSHOT_DIR is set, the island renders itself (never the screen behind it)
    /// to a PNG once its motion has settled, so visual checks don't capture the user's other windows.
    /// </summary>
    private void Snapshot(string label)
    {
        if (SnapshotDir is null)
        {
            return;
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (Content is not FrameworkElement root || root.ActualWidth < 1)
            {
                return;
            }
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)(root.ActualWidth * 2), (int)(root.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            var frame = new DrawingVisual();
            using (DrawingContext dc = frame.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A)), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            }
            bmp.Render(frame);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            System.IO.Directory.CreateDirectory(SnapshotDir);
            using var file = System.IO.File.Create(System.IO.Path.Combine(SnapshotDir, $"notch-{++_snapshot:00}-{label}.png"));
            png.Save(file);
        };
        timer.Start();
    }

    private void Announce(string text, bool assertive)
    {
        LiveText.Text = text;
        AutomationProperties.SetLiveSetting(LiveText, assertive ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
        (UIElementAutomationPeer.FromElement(LiveText) ?? UIElementAutomationPeer.CreatePeerForElement(LiveText))
            ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
