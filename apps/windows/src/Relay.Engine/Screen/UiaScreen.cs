using System.Runtime.InteropServices;
using System.Windows.Automation;
using Relay.Engine.Platform;
using static Relay.Engine.Platform.NativeMethods;

namespace Relay.Engine.Screen;

/// <summary>What the screen agent can see and do on Windows. Null-free: failures come back as a reason.</summary>
public interface IScreenAccess
{
    /// <summary>The app window in front (never Relay's own) as numbered elements; null if it can't be read.</summary>
    ScreenSnapshot? Snapshot();
    /// <summary>
    /// Press element [id] of the last snapshot (right-click when <paramref name="secondary"/>), but only if it
    /// is still the element policy approved (<paramref name="expectedLabel"/>); null when done, else why not.
    /// </summary>
    Task<string?> TapAsync(int id, bool secondary, string expectedLabel);
    /// <summary>What's on screen now, as a signature, WITHOUT renumbering the elements actions refer to.</summary>
    int? PeekSignature();
    /// <summary>Replace the text of field [id]; (why not, field text afterwards).</summary>
    (string? Why, string? Text) SetText(int id, string text);
    string? Scroll(string direction, int? id);
    string? PressKey(string key);
    string? Back();
    string? Home();
    /// <summary>Raised just before an element is pressed (Normal Mode draws a highlight there).</summary>
    event Action<(int Left, int Top, int Right, int Bottom)>? Highlight;
}

/// <summary>
/// Reads and operates the window in front through Windows UI Automation — the same tree Narrator and
/// NVDA read — like a person with a keyboard and mouse would. Password fields are never read or filled.
/// </summary>
public sealed class UiaScreen : IScreenAccess
{
    private const int MaxElements = 150;
    private readonly Dictionary<int, AutomationElement> _nodes = [];
    private ScreenSnapshot? _last;
    private IntPtr _window;

    public event Action<(int Left, int Top, int Right, int Bottom)>? Highlight;

    public ScreenSnapshot? Snapshot() => Read(remember: true);

    public int? PeekSignature() => Read(remember: false)?.Signature;

    private ScreenSnapshot? Read(bool remember)
    {
        WindowInfo? target = TargetWindow();
        if (target is null)
        {
            return null;
        }
        _window = target.Handle;
        AutomationElement root;
        try
        {
            root = AutomationElement.FromHandle(target.Handle);
        }
        catch (Exception e) when (e is ElementNotAvailableException or ArgumentException or COMException)
        {
            return null;
        }
        var cache = new CacheRequest { TreeScope = TreeScope.Element, AutomationElementMode = AutomationElementMode.Full };
        foreach (AutomationProperty p in Props)
        {
            cache.Add(p);
        }
        var elements = new List<UiElement>();
        var nodes = new Dictionary<int, AutomationElement>();
        AutomationElementCollection found;
        using (cache.Activate())
        {
            try
            {
                found = root.FindAll(TreeScope.Descendants, new AndCondition(
                    new PropertyCondition(AutomationElement.IsControlElementProperty, true),
                    new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
            }
            catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException)
            {
                return null;
            }
        }
        foreach (AutomationElement el in found)
        {
            if (elements.Count >= MaxElements)
            {
                break;
            }
            try
            {
                UiElement? u = Describe(el, elements.Count + 1);
                if (u is not null)
                {
                    elements.Add(u);
                    nodes[u.Id] = el;
                }
            }
            catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException)
            {
                // element went away while reading: skip it
            }
        }
        var snapshot = new ScreenSnapshot(AppName(target), target.ProcessName, target.Title, elements);
        if (remember)
        {
            // Only a snapshot shown to the planner/user defines what element numbers mean.
            _nodes.Clear();
            foreach ((int id, AutomationElement el) in nodes)
            {
                _nodes[id] = el;
            }
            _last = snapshot;
        }
        return snapshot;
    }

    private static readonly AutomationProperty[] Props =
    [
        AutomationElement.NameProperty, AutomationElement.ControlTypeProperty, AutomationElement.IsEnabledProperty,
        AutomationElement.BoundingRectangleProperty, AutomationElement.HasKeyboardFocusProperty, AutomationElement.IsPasswordProperty,
        AutomationElement.IsInvokePatternAvailableProperty, AutomationElement.IsTogglePatternAvailableProperty,
        AutomationElement.IsValuePatternAvailableProperty, AutomationElement.IsSelectionItemPatternAvailableProperty,
        AutomationElement.IsExpandCollapsePatternAvailableProperty, AutomationElement.IsScrollPatternAvailableProperty,
        AutomationElement.HelpTextProperty, TogglePattern.ToggleStateProperty, SelectionItemPattern.IsSelectedProperty,
        ExpandCollapsePattern.ExpandCollapseStateProperty, ValuePattern.ValueProperty, ValuePattern.IsReadOnlyProperty,
    ];

    private static UiElement? Describe(AutomationElement el, int id)
    {
        ControlType type = (ControlType)el.GetCachedPropertyValue(AutomationElement.ControlTypeProperty);
        string name = (el.GetCachedPropertyValue(AutomationElement.NameProperty) as string ?? string.Empty).Trim();
        bool password = el.GetCachedPropertyValue(AutomationElement.IsPasswordProperty) is true;
        bool invoke = el.GetCachedPropertyValue(AutomationElement.IsInvokePatternAvailableProperty) is true;
        bool toggle = el.GetCachedPropertyValue(AutomationElement.IsTogglePatternAvailableProperty) is true;
        bool value = el.GetCachedPropertyValue(AutomationElement.IsValuePatternAvailableProperty) is true;
        bool select = el.GetCachedPropertyValue(AutomationElement.IsSelectionItemPatternAvailableProperty) is true;
        bool expand = el.GetCachedPropertyValue(AutomationElement.IsExpandCollapsePatternAvailableProperty) is true;
        bool scroll = el.GetCachedPropertyValue(AutomationElement.IsScrollPatternAvailableProperty) is true;
        bool readOnly = value && el.GetCachedPropertyValue(ValuePattern.IsReadOnlyProperty) is true;
        bool editable = (type == ControlType.Edit || type == ControlType.Document) && value && !readOnly;
        bool clickable = invoke || toggle || select || expand;
        string role = Role(type, password, editable);
        if (role is "text" or "image" or "other" && name.Length == 0)
        {
            return null;
        }
        if (!clickable && !editable && !scroll && name.Length == 0)
        {
            return null;
        }
        var states = new List<string>();
        if (toggle && el.GetCachedPropertyValue(TogglePattern.ToggleStateProperty) is ToggleState ts)
        {
            states.Add(ts == ToggleState.On ? "on" : ts == ToggleState.Off ? "off" : "mixed");
        }
        if (select && el.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty) is true)
        {
            states.Add("selected");
        }
        if (expand && el.GetCachedPropertyValue(ExpandCollapsePattern.ExpandCollapseStateProperty) is ExpandCollapseState ec && ec != ExpandCollapseState.LeafNode)
        {
            states.Add(ec == ExpandCollapseState.Expanded ? "expanded" : "collapsed");
        }
        if (el.GetCachedPropertyValue(AutomationElement.IsEnabledProperty) is false)
        {
            states.Add("disabled");
        }
        if (el.GetCachedPropertyValue(AutomationElement.HasKeyboardFocusProperty) is true)
        {
            states.Add("focused");
        }
        if (editable && !password)
        {
            string text = el.GetCachedPropertyValue(ValuePattern.ValueProperty) as string ?? string.Empty;
            states.Add(text.Length == 0 ? "empty" : $"contains: {(text.Length > 40 ? text[..40] + "…" : text)}");
        }
        System.Windows.Rect r = (System.Windows.Rect)el.GetCachedPropertyValue(AutomationElement.BoundingRectangleProperty);
        (int, int, int, int)? bounds = r.IsEmpty ? null : ((int)r.Left, (int)r.Top, (int)r.Right, (int)r.Bottom);
        string label = password ? (name.Length > 0 ? name : "Password") : name;
        return new UiElement(id, role, label.Length > 120 ? label[..120] : label, states, clickable, editable, scroll, bounds);
    }

    private static string Role(ControlType t, bool password, bool editable) => t switch
    {
        _ when password => "password",
        _ when editable => "field",
        _ when t == ControlType.Button || t == ControlType.SplitButton => "button",
        _ when t == ControlType.Hyperlink => "link",
        _ when t == ControlType.CheckBox => "checkbox",
        _ when t == ControlType.RadioButton => "radio",
        _ when t == ControlType.TabItem => "tab",
        _ when t == ControlType.MenuItem || t == ControlType.Menu || t == ControlType.MenuBar => "menu",
        _ when t == ControlType.ListItem || t == ControlType.TreeItem || t == ControlType.DataItem => "item",
        _ when t == ControlType.Slider || t == ControlType.Spinner => "slider",
        _ when t == ControlType.Image => "image",
        _ when t == ControlType.Text => "text",
        _ when t == ControlType.Header || t == ControlType.HeaderItem => "heading",
        _ when t == ControlType.List || t == ControlType.Tree || t == ControlType.DataGrid || t == ControlType.Table => "list",
        _ when t == ControlType.ComboBox => "menu",
        _ when t == ControlType.Edit || t == ControlType.Document => "text",
        _ => "other",
    };

    // ------------------------------------------------------------------ acting

    private AutomationElement? Live(int id)
    {
        if (!_nodes.TryGetValue(id, out AutomationElement? el))
        {
            return null;
        }
        try
        {
            _ = el.Current.ProcessId; // throws when the element is gone
            return el;
        }
        catch (ElementNotAvailableException)
        {
            return null;
        }
    }

    public async Task<string?> TapAsync(int id, bool secondary, string expectedLabel)
    {
        AutomationElement? el = Live(id);
        if (el is null)
        {
            return "That item isn't on the screen any more.";
        }
        try
        {
            // Never press something other than what policy approved.
            string now = el.Current.IsPassword ? "Password" : el.Current.Name.Trim();
            // The live element AND the numbered snapshot must both still be exactly what policy approved
            // (expectedLabel; an unlabelled element was approved by its role).
            string live = now.Length > 120 ? now[..120] : now;
            UiElement? approved = _last?.Element(id);
            bool labelled = live == expectedLabel && approved?.Label == expectedLabel;
            bool unlabelled = live.Length == 0 && approved is { Label.Length: 0 } && approved.Role == expectedLabel;
            if (!labelled && !unlabelled)
            {
                return "The screen changed before I could press that, so I didn't.";
            }
            if (!el.Current.IsEnabled)
            {
                return "That item is turned off (disabled) right now.";
            }
            System.Windows.Rect r = el.Current.BoundingRectangle;
            if (!r.IsEmpty)
            {
                Highlight?.Invoke(((int)r.Left, (int)r.Top, (int)r.Right, (int)r.Bottom));
                await Task.Delay(220);
            }
            if (!secondary)
            {
                if (el.TryGetCurrentPattern(InvokePattern.Pattern, out object? inv))
                {
                    ((InvokePattern)inv).Invoke();
                    return null;
                }
                if (el.TryGetCurrentPattern(TogglePattern.Pattern, out object? tog))
                {
                    ((TogglePattern)tog).Toggle();
                    return null;
                }
                if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object? sel))
                {
                    ((SelectionItemPattern)sel).Select();
                    return null;
                }
                if (el.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out object? exp))
                {
                    var p = (ExpandCollapsePattern)exp;
                    if (p.Current.ExpandCollapseState == ExpandCollapseState.Expanded) p.Collapse(); else p.Expand();
                    return null;
                }
            }
            // Drawn controls without patterns: click its middle like a mouse would.
            if (r.IsEmpty)
            {
                return "That item can't be pressed.";
            }
            Mouse.Click((int)(r.Left + r.Width / 2), (int)(r.Top + r.Height / 2), secondary);
            return null;
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException)
        {
            return "That item didn't respond.";
        }
    }

    public (string? Why, string? Text) SetText(int id, string text)
    {
        AutomationElement? el = Live(id);
        if (el is null)
        {
            return ("That field isn't on the screen any more.", null);
        }
        try
        {
            if (el.Current.IsPassword)
            {
                return ("That's a password field. You type passwords yourself; I never do.", null);
            }
            if (el.TryGetCurrentPattern(ValuePattern.Pattern, out object? v) && !((ValuePattern)v).Current.IsReadOnly)
            {
                ((ValuePattern)v).SetValue(text);
                return (null, ((ValuePattern)v).Current.Value);
            }
            el.SetFocus();
            return Keyboard.TypeText(text) ? (null, null) : ("Typing was blocked.", null);
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException)
        {
            return ("That field didn't accept text.", null);
        }
    }

    public string? Scroll(string direction, int? id)
    {
        AutomationElement? el = id is int i ? Live(i) : _nodes.Values.FirstOrDefault(n =>
        {
            try { return n.TryGetCurrentPattern(ScrollPattern.Pattern, out _); }
            catch (ElementNotAvailableException) { return false; }
        });
        try
        {
            if (el is not null && el.TryGetCurrentPattern(ScrollPattern.Pattern, out object? sp))
            {
                var p = (ScrollPattern)sp;
                switch (direction)
                {
                    case "down" when p.Current.VerticallyScrollable: p.ScrollVertical(ScrollAmount.LargeIncrement); return null;
                    case "up" when p.Current.VerticallyScrollable: p.ScrollVertical(ScrollAmount.LargeDecrement); return null;
                    case "right" when p.Current.HorizontallyScrollable: p.ScrollHorizontal(ScrollAmount.LargeIncrement); return null;
                    case "left" when p.Current.HorizontallyScrollable: p.ScrollHorizontal(ScrollAmount.LargeDecrement); return null;
                }
            }
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException)
        {
            // fall back to the wheel
        }
        if (_window == IntPtr.Zero || !GetWindowRect(_window, out RECT w))
        {
            return "I couldn't scroll here.";
        }
        Mouse.Wheel((w.Left + w.Right) / 2, (w.Top + w.Bottom) / 2, direction is "up" or "left" ? 3 : -3, horizontal: direction is "left" or "right");
        return null;
    }

    public string? PressKey(string key)
    {
        ushort vk = key switch
        {
            "enter" => 0x0D, "tab" => 0x09, "escape" => 0x1B, "space" => 0x20,
            "up" => 0x26, "down" => 0x28, "left" => 0x25, "right" => 0x27,
            _ => 0,
        };
        if (vk == 0)
        {
            return $"I don't know the {key} key.";
        }
        FocusTarget();
        return Keyboard.Tap(vk) ? null : "The key press was blocked.";
    }

    /// <summary>Alt+Left: "back" in browsers, Explorer and most apps.</summary>
    public string? Back()
    {
        FocusTarget();
        return Keyboard.Chord(0x12, 0x25) ? null : "The key press was blocked.";
    }

    /// <summary>Windows+D: show the desktop.</summary>
    public string? Home() => Keyboard.Chord(0x5B, 0x44) ? null : "The key press was blocked.";

    private void FocusTarget()
    {
        if (_window != IntPtr.Zero && WindowManager.Exists(_window))
        {
            WindowManager.Focus(_window);
        }
    }

    /// <summary>The app window in front; when Relay's own window is in front, the one just behind it.</summary>
    private static WindowInfo? TargetWindow()
    {
        WindowInfo? fg = WindowManager.Foreground();
        if (fg is not null && fg.ProcessId != Environment.ProcessId && !WindowManager.IsShellWindow(fg.Handle))
        {
            return fg;
        }
        return WindowManager.VisibleWindows().FirstOrDefault();
    }

    private static string AppName(WindowInfo w)
    {
        try
        {
            string? desc = System.Diagnostics.Process.GetProcessById(w.ProcessId).MainModule?.FileVersionInfo.FileDescription;
            return string.IsNullOrWhiteSpace(desc) ? w.ProcessName : desc;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return w.ProcessName;
        }
    }
}
