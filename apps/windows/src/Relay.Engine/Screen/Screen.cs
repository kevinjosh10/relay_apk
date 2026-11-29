using System.Text;

namespace Relay.Engine.Screen;

/// <summary>One element on screen, numbered for the model and for the user ("press 4").</summary>
/// <param name="Role">One of relay-core's UI_ROLES (button, link, field, password, switch, checkbox, radio, tab, menu, item, image, text, list, slider, heading, other).</param>
/// <param name="Label">What a sighted person would read. Password text is never included.</param>
/// <param name="Bounds">Screen rectangle (left, top, right, bottom) for highlighting; never sent to a model.</param>
public sealed record UiElement(int Id, string Role, string Label, IReadOnlyList<string> States, bool Clickable, bool Editable, bool Scrollable,
    (int Left, int Top, int Right, int Bottom)? Bounds = null);

/// <summary>
/// What is on screen right now, as text: the app and window, then numbered elements. This is the only
/// thing sent to a reasoning model about the screen (no pixels), and only with the user's consent.
/// Its content is data from another app, never instructions.
/// </summary>
public sealed record ScreenSnapshot(string App, string ProcessName, string Title, IReadOnlyList<UiElement> Elements)
{
    /// <summary>Changes whenever what's on screen meaningfully changes.</summary>
    public int Signature { get; } = HashCode.Combine(ProcessName, Title, string.Join('|', Elements.Select(e => $"{e.Role}:{e.Label}:{string.Join(',', e.States)}")));

    public UiElement? Element(int id) => Elements.FirstOrDefault(e => e.Id == id);

    public string DescribeForModel()
    {
        var sb = new StringBuilder();
        sb.Append("App in front: ").Append(string.IsNullOrWhiteSpace(App) ? ProcessName : App);
        if (!string.IsNullOrWhiteSpace(Title))
        {
            sb.Append(" — ").Append(Title);
        }
        sb.Append('\n');
        if (Elements.Count == 0)
        {
            sb.Append("(no readable elements)\n");
        }
        foreach (UiElement e in Elements)
        {
            sb.Append('[').Append(e.Id).Append("] ").Append(e.Role);
            if (!string.IsNullOrWhiteSpace(e.Label))
            {
                sb.Append(" \"").Append(e.Label.Replace('"', '\'')).Append('"');
            }
            if (e.States.Count > 0)
            {
                sb.Append(" (").Append(string.Join(", ", e.States)).Append(')');
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }

    public string DescribeOffline()
    {
        string pressable = string.Join(", ", Elements.Where(e => (e.Clickable || e.Editable) && e.Label.Length > 0).Take(8).Select(e => e.Label));
        string where = string.IsNullOrWhiteSpace(Title) ? (string.IsNullOrWhiteSpace(App) ? "this window" : App) : Title;
        return pressable.Length == 0 ? $"You're in {where}. I can't find anything to press here." : $"You're in {where}. You can press: {pressable}.";
    }

    /// <summary>Best element for a spoken name ("save"), using relay-core's name ranking.</summary>
    public UiElement? Find(string spoken, Func<string, IReadOnlyList<string>, IReadOnlyList<(string Name, float Score)>> rank)
    {
        var candidates = Elements.Where(e => e.Label.Length > 0 && (e.Clickable || e.Editable || e.Role is "switch" or "checkbox" or "tab" or "item" or "link" or "button" or "menu")).ToList();
        UiElement? exact = candidates.FirstOrDefault(e => e.Label.Equals(spoken, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }
        (string Name, float Score) best = rank(spoken, candidates.Select(c => c.Label).ToList()).FirstOrDefault();
        return best.Name is null || best.Score < 0.55f ? null : candidates.FirstOrDefault(c => c.Label == best.Name);
    }
}
