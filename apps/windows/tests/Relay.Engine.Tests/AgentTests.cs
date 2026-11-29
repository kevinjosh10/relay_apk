using System.Text.Json.Nodes;
using Relay.Engine.Core;
using Relay.Engine.Providers;
using Relay.Engine.Screen;

namespace Relay.Engine.Tests;

public sealed class ScreenAgentTests
{
    private readonly RelayCore _core = new();

    private static UiElement El(int id, string role, string label, params string[] states) =>
        new(id, role, label, states, role is "button" or "item" or "switch", role == "field", false);

    private static readonly ScreenSnapshot Settings = new("Settings", "SystemSettings", "Bluetooth & devices",
    [
        El(1, "heading", "Bluetooth & devices"), El(2, "switch", "Bluetooth", "off"), El(3, "item", "Printers & scanners"),
        El(4, "button", "Add device"), El(5, "item", "Mouse"),
    ]);

    [Fact]
    public void New_action_kinds_round_trip_through_relay_core()
    {
        Assert.IsType<Back>(_core.Plan("go back", isFinal: true, Autonomy.Assist).Steps.Single().Action);
        Assert.IsType<DescribeScreen>(_core.Plan("what's on my screen", isFinal: true, Autonomy.Assist).Steps.Single().Action);
        Assert.Equal(new TapLabel("save"), _core.Plan("click save", isFinal: true, Autonomy.Assist).Steps.Single().Action);
        DecideResult d = _core.Decide(new JsonArray(
            new JsonObject { ["kind"] = "tap", ["target"] = 4, ["label"] = "Add device", ["role"] = "button" },
            new JsonObject { ["kind"] = "tap", ["target"] = 7, ["label"] = "Send", ["role"] = "button" },
            new JsonObject { ["kind"] = "set_text", ["target"] = 2, ["label"] = "Password", ["role"] = "password", ["text"] = "x" }), true, Autonomy.Assist);
        Assert.IsType<Allow>(d.Steps[0].Decision);
        Assert.IsType<Confirm>(d.Steps[1].Decision);   // "Send" is always confirmed
        Assert.IsType<Deny>(d.Steps[2].Decision);      // passwords are never filled
    }

    [Fact]
    public void Done_is_refused_while_the_requested_switch_shows_the_opposite()
    {
        Assert.Contains("still shows off", Assistant.ToggleNotDone("turn on bluetooth", Settings));
        Assert.Null(Assistant.ToggleNotDone("turn off bluetooth", Settings));
        Assert.Null(Assistant.ToggleNotDone("open printers", Settings));
    }

    [Fact]
    public void Narrator_says_where_you_are_and_what_changed()
    {
        var desktop = new ScreenSnapshot("File Explorer", "explorer", "Home", [El(1, "item", "Documents")]);
        Assert.StartsWith("Now in Settings", Narrator.Delta(desktop, Settings, Narration.Essential));
        ScreenSnapshot on = Settings with { Elements = Settings.Elements.Select(e => e.Label == "Bluetooth" ? e with { States = ["on"] } : e).ToList() };
        Assert.Contains("Bluetooth is now on", Narrator.Delta(Settings, on, Narration.Balanced));
        Assert.Null(Narrator.Delta(Settings, Settings, Narration.Balanced));
        Assert.True(Narrator.Describe(Settings, Narration.Essential).Length < Narrator.Describe(Settings, Narration.Complete).Length);
        Assert.Equal("Bluetooth, switch, off", Narrator.Spoken(Settings.Elements[1]));
    }

    [Fact]
    public void Elements_are_found_by_spoken_name()
    {
        UiElement? e = Settings.Find("add device", (name, names) => _core.ResolveName(name, names, 1).Select(m => (m.Candidate, m.Score)).ToList());
        Assert.Equal(4, e?.Id);
    }

    [Theory]
    [InlineData("http://192.168.1.20:31415/v1", false, false)] // leaves the PC: needs consent
    [InlineData("http://192.168.1.20:31415/v1", true, true)]
    [InlineData("http://10.0.0.5/v1", true, true)]
    [InlineData("http://example.com/v1", true, false)]         // internet: https only
    [InlineData("http://127.0.0.1:31415/v1", false, true)]     // this computer
    public void Http_only_to_this_computer_or_the_private_network(string url, bool allowCloud, bool ok) =>
        Assert.Equal(ok, EndpointPolicy.TryResolve(url, allowCloud, out _, out _));

    [Fact]
    public void FreeLLMAPI_defaults_to_its_desktop_app_on_this_computer()
    {
        ProviderInfo p = ReasoningService.Find("freellmapi")!;
        Assert.True(ReasoningService.TryGetEndpoint(p, new ReasoningSettings(), out Uri? uri, out _));
        Assert.Equal("http://127.0.0.1:31415/v1", uri!.AbsoluteUri.TrimEnd('/'));
    }
}
