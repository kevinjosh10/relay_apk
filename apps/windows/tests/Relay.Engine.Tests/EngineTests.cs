using Relay.Engine;
using Relay.Engine.Core;
using Relay.Engine.Data;
using Relay.Engine.Platform;

namespace Relay.Engine.Tests;

public sealed class RelayCoreInteropTests
{
    private readonly RelayCore _core = new();

    [Fact]
    public void Plan_deserializes_actions_and_policy_decisions()
    {
        PlanResult plan = _core.Plan("open notepad and close chrome", isFinal: true, Autonomy.Assist);

        Assert.Equal(2, plan.Steps.Count);
        Assert.Equal(new OpenApp("Notepad"), plan.Steps[0].Action);
        Assert.IsType<Allow>(plan.Steps[0].Decision);
        Assert.Equal(new CloseApp("Google Chrome"), plan.Steps[1].Action);
        Assert.IsType<Confirm>(plan.Steps[1].Decision);
        Assert.True(plan.NeedsConfirmation);
    }

    [Fact]
    public void Partial_transcripts_are_denied_across_the_boundary()
    {
        PlanResult plan = _core.Plan("open notepad", isFinal: false, Autonomy.Delegate);
        Assert.IsType<Deny>(plan.Steps[0].Decision);
    }

    [Fact]
    public void Multi_step_site_navigation_round_trips()
    {
        PlanResult plan = _core.Plan("open yt, and go to shorts in yt", isFinal: true, Autonomy.Assist);
        Assert.Equal("https://www.youtube.com/shorts", Assert.IsType<OpenUrl>(plan.Steps[1].Action).Url);
    }

    [Fact]
    public void Resolve_name_ranks_real_candidates()
    {
        IReadOnlyList<NameMatch> m = _core.ResolveName("spotfy", ["Steam", "Spotify", "Skype"]);
        Assert.Equal("Spotify", m[0].Candidate);
    }

    [Fact]
    public void Invalid_voice_transition_is_a_typed_error()
    {
        var ex = Assert.Throws<RelayCoreException>(() =>
            _core.VoiceStep(VoiceSession.Idle, new System.Text.Json.Nodes.JsonObject { ["event"] = "confirmed" }));
        Assert.Equal("invalid_transition", ex.Code);
    }
}

public sealed class HistoryStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"relay-test-{Guid.NewGuid():N}.db");

    [Fact]
    public void Entries_come_back_newest_first_and_only_completed_count()
    {
        var store = new HistoryStore(_path);
        store.Add("open notepad", "Open Notepad", Outcome.Completed, "window seen", 420);
        store.Add("close chrome", "Close Google Chrome", Outcome.Cancelled, "declined", 0);

        IReadOnlyList<HistoryEntry> recent = store.Recent();
        Assert.Equal("Close Google Chrome", recent[0].Description);
        Assert.Equal(Outcome.Cancelled, recent[0].Outcome);
        Assert.Equal(1, store.CompletedCount());
    }

    [Fact]
    public void Reopening_an_existing_database_keeps_its_data()
    {
        new HistoryStore(_path).Add("u", "d", Outcome.Unverified, "x", 1);
        Assert.Single(new HistoryStore(_path).Recent());
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }
}

public sealed class ConversationRulesTests
{
    [Theory]
    [InlineData("yes", true)]
    [InlineData("Yeah, do it.", true)]
    [InlineData("go ahead", true)]
    [InlineData("no", false)]
    [InlineData("cancel that", false)]
    [InlineData("don't", false)]
    [InlineData("yes no wait", null)]
    [InlineData("maybe later", null)]
    [InlineData("﻿no", false)]
    [InlineData("ye​s", true)]
    public void Yes_no_answers_are_read_safely(string reply, bool? expected) =>
        Assert.Equal(expected, Assistant.ParseYesNo(reply));

    [Fact]
    public void Earcons_are_valid_wav()
    {
        byte[] wav = Earcons.Tone((660, 50));
        Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
        Assert.Equal("WAVE"u8.ToArray(), wav[8..12]);
        Assert.Equal(44 + 22050 * 50 / 1000 * 2, wav.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad id")]
    [InlineData("../evil")]
    public void Credential_provider_ids_are_validated_before_touching_the_store(string id) =>
        Assert.Throws<ArgumentException>(() => CredentialStore.Save(id, "secret"));
}
