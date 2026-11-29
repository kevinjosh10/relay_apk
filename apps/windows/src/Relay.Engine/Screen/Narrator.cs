namespace Relay.Engine.Screen;

/// <summary>How much Relay says about a screen (Accessibility Mode; PRODUCT_SPEC Addendum E).</summary>
public enum Narration { Essential, Balanced, Detailed, Complete }

/// <summary>
/// Turns screens into speech for people who can't see them: what changed (Delta), where you are, what
/// needs attention (a dialog), then the most useful things to do — never a blind top-to-bottom read.
/// Same rules as the Android Narrator.
/// </summary>
public static class Narrator
{
    private static readonly HashSet<string> Important = ["button", "field", "switch", "checkbox", "tab", "heading", "link", "item", "menu"];

    public static string? Delta(ScreenSnapshot? before, ScreenSnapshot? after, Narration level)
    {
        if (after is null)
        {
            return null;
        }
        var parts = new List<string>();
        bool appChanged = before is null || before.ProcessName != after.ProcessName;
        if (appChanged)
        {
            parts.Add($"Now in {(string.IsNullOrWhiteSpace(after.App) ? "another app" : after.App)}{(after.Title.Length > 0 && after.Title != after.App ? $", {after.Title}" : "")}.");
        }
        else if (before!.Title != after.Title && after.Title.Length > 0)
        {
            parts.Add($"{after.Title}.");
        }
        if (Dialog(after) is { } d)
        {
            parts.Add(d);
        }
        if (level >= Narration.Balanced)
        {
            var news = after.Elements.Where(e => e.Label.Length > 0 && Important.Contains(e.Role) && before?.Elements.All(b => b.Label != e.Label) != false)
                .Take(level == Narration.Balanced ? 3 : 6).ToList();
            if (!appChanged && news.Count > 0)
            {
                parts.Add("New: " + string.Join(", ", news.Select(e => Spoken(e, level))) + ".");
            }
            parts.AddRange(ChangedStates(before, after));
        }
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    public static string Describe(ScreenSnapshot s, Narration level)
    {
        var parts = new List<string> { $"{(s.App.Length > 0 ? s.App : "This window")}{(s.Title.Length > 0 && s.Title != s.App ? $", {s.Title}" : "")}." };
        if (Dialog(s) is { } d)
        {
            parts.Add(d);
        }
        var actionable = s.Elements.Where(e => e.Label.Length > 0 && (e.Clickable || e.Editable)).ToList();
        switch (level)
        {
            case Narration.Essential when actionable.Count > 0:
                parts.Add($"{actionable.Count} things to press. Say “more detail” to hear them.");
                break;
            case Narration.Balanced when actionable.Count > 0:
                parts.Add("You can: " + string.Join(", ", actionable.Take(4).Select(e => e.Label)) + ".");
                break;
            case Narration.Detailed when actionable.Count > 0:
                parts.Add(string.Join(". ", actionable.Take(10).Select(e => Spoken(e, level))) + ".");
                break;
            case Narration.Complete:
                parts.Add(string.Join(". ", s.Elements.Where(e => e.Label.Length > 0).Select(e => $"{e.Id}, {Spoken(e, level)}")) + ".");
                break;
        }
        return string.Join(" ", parts);
    }

    public static string Spoken(UiElement e, Narration level = Narration.Detailed)
    {
        if (level == Narration.Essential)
        {
            return e.Label;
        }
        string role = e.Role switch
        {
            "item" or "text" or "other" => string.Empty,
            "field" => e.States.Contains("empty") ? "edit, empty" : "edit",
            _ => e.Role,
        };
        string states = string.Join(" ", e.States.Where(s => s is "on" or "off" or "selected" or "disabled" or "expanded" or "collapsed"));
        return string.Join(", ", new[] { e.Label, role, states }.Where(x => x.Length > 0));
    }

    private static string? Dialog(ScreenSnapshot s)
    {
        string[] words = ["ok", "cancel", "yes", "no", "allow", "don't allow", "save", "don't save", "close", "retry", "continue"];
        var choices = s.Elements.Where(e => e.Role == "button" && e.Label.Length <= 24 && words.Contains(e.Label.ToLowerInvariant().Replace('’', '\''))).Select(e => e.Label).ToList();
        if (choices.Count < 2)
        {
            return null;
        }
        string? question = s.Elements.FirstOrDefault(e => e.Role is "text" or "heading" && e.Label.TrimEnd().EndsWith('?'))?.Label;
        return string.Join(" ", new[] { question, $"Choices: {string.Join(", ", choices)}." }.Where(x => x is not null));
    }

    private static IEnumerable<string> ChangedStates(ScreenSnapshot? before, ScreenSnapshot after)
    {
        if (before is null || before.ProcessName != after.ProcessName)
        {
            yield break;
        }
        int n = 0;
        foreach (UiElement e in after.Elements)
        {
            UiElement? old = before.Elements.FirstOrDefault(b => b.Label == e.Label && b.Role == e.Role);
            string? now = e.States.FirstOrDefault(s => s is "on" or "off");
            string? was = old?.States.FirstOrDefault(s => s is "on" or "off");
            if (now is not null && was is not null && now != was && n++ < 3)
            {
                yield return $"{e.Label} is now {now}.";
            }
        }
    }

    public static Narration Up(this Narration n) => (Narration)Math.Min((int)n + 1, (int)Narration.Complete);
    public static Narration Down(this Narration n) => (Narration)Math.Max((int)n - 1, 0);
}
