using System.Net;
using System.Speech.AudioFormat;
using System.Text;
using System.Text.Json.Nodes;
using Relay.Engine.Speech;

namespace Relay.Engine.Tests;

/// <summary>
/// Request/response contracts for the cloud speech adapters, checked against the documented
/// APIs (Sarvam speech-to-text and text-to-speech, OpenAI /audio/*). The HTTP handler below only
/// records the request and returns a documented response shape; live behaviour is verified
/// separately with real keys and recorded in docs/PROGRESS.md.
/// </summary>
public sealed class SpeechServiceContractTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("relay-speech-").FullName;
    private readonly RecordingHandler _handler = new();

    private SpeechService Service(SpeechSettings settings, bool allowCloud = true)
    {
        var s = new SpeechService(new HttpClient(_handler), Path.Combine(_dir, "speech.json"), () => allowCloud, id => $"test-key-{id}");
        s.Save(settings);
        return s;
    }

    private static readonly byte[] Wav = SpeechService.WavFromPcm16(new byte[3200], 16000);

    [Fact]
    public async Task Sarvam_transcription_sends_the_documented_multipart_request()
    {
        _handler.Reply = """{"request_id":"r1","transcript":" open the calculator ","language_code":"en-IN"}""";
        SpeechService s = Service(new SpeechSettings { SttProvider = "sarvam" });

        SpeechResult r = await s.TranscribeAsync(Wav, CancellationToken.None);

        Assert.True(r.Ok, r.Message);
        Assert.Equal("open the calculator", r.Text);
        Assert.Equal("https://api.sarvam.ai/speech-to-text", _handler.Uri);
        Assert.Equal("test-key-sarvam", _handler.Headers["api-subscription-key"]);
        Assert.Null(_handler.Authorization);
        Assert.Contains("name=model", _handler.Body);
        Assert.Contains("saaras:v4", _handler.Body);
        Assert.Contains("name=mode", _handler.Body);
        Assert.Contains("transcribe", _handler.Body);
        Assert.Contains("name=language_code", _handler.Body);
        Assert.Contains("unknown", _handler.Body);
        Assert.Contains("filename=utterance.wav", _handler.Body);
    }

    [Fact]
    public async Task OpenAi_transcription_uses_bearer_and_iso_language()
    {
        _handler.Reply = """{"text":"what time is it"}""";
        SpeechService s = Service(new SpeechSettings { SttProvider = "openai", SttModel = "whisper-1", SttLanguage = "en-IN" });

        SpeechResult r = await s.TranscribeAsync(Wav, CancellationToken.None);

        Assert.True(r.Ok, r.Message);
        Assert.Equal("what time is it", r.Text);
        Assert.Equal("https://api.openai.com/v1/audio/transcriptions", _handler.Uri);
        Assert.Equal("Bearer test-key-openai", _handler.Authorization);
        Assert.Contains("whisper-1", _handler.Body);
        Assert.Matches("name=language\\s+en\\s", _handler.Body);
    }

    [Fact]
    public async Task Sarvam_voice_decodes_base64_wav_clips()
    {
        _handler.Reply = new JsonObject { ["request_id"] = "r2", ["audios"] = new JsonArray(Convert.ToBase64String(Wav)) }.ToJsonString();
        SpeechService s = Service(new SpeechSettings { TtsProvider = "sarvam", TtsVoice = "priya" });

        SpeechResult r = await s.SynthesizeAsync("Done. Calculator is open.", CancellationToken.None);

        Assert.True(r.Ok, r.Message);
        Assert.Equal(Wav, Assert.Single(r.Audio!));
        Assert.Equal("https://api.sarvam.ai/text-to-speech", _handler.Uri);
        JsonNode body = JsonNode.Parse(_handler.Body)!;
        Assert.Equal("Done. Calculator is open.", body["text"]!.GetValue<string>());
        Assert.Equal("en-IN", body["language_code"]!.GetValue<string>());
        Assert.Equal("bulbul:v3", body["model"]!.GetValue<string>());
        Assert.Equal("priya", body["speaker"]!.GetValue<string>());
        Assert.Equal("wav", body["output_audio_codec"]!.GetValue<string>());
    }

    [Fact]
    public async Task OpenAi_voice_asks_for_wav_and_returns_the_bytes()
    {
        _handler.ReplyBytes = Wav;
        SpeechService s = Service(new SpeechSettings { TtsProvider = "openai" });

        SpeechResult r = await s.SynthesizeAsync("Hello.", CancellationToken.None);

        Assert.True(r.Ok, r.Message);
        Assert.Equal("https://api.openai.com/v1/audio/speech", _handler.Uri);
        JsonNode body = JsonNode.Parse(_handler.Body)!;
        Assert.Equal("wav", body["response_format"]!.GetValue<string>());
        Assert.Equal("alloy", body["voice"]!.GetValue<string>());
        Assert.Equal("Hello.", body["input"]!.GetValue<string>());
    }

    [Fact]
    public async Task Custom_speech_uses_its_own_key_never_the_reasoning_gateway_key()
    {
        _handler.Reply = "{\"text\":\"hi\"}";
        SpeechService s = Service(new SpeechSettings { SttProvider = "custom", CustomBaseUrl = "https://speech.example.net/v1" });

        await s.TranscribeAsync(Wav, CancellationToken.None);

        Assert.Equal("https://speech.example.net/v1/audio/transcriptions", _handler.Uri);
        Assert.Equal("Bearer test-key-custom-speech", _handler.Authorization);
    }

    [Fact]
    public async Task Nothing_is_sent_while_cloud_is_off()
    {
        SpeechService s = Service(new SpeechSettings { SttProvider = "sarvam", TtsProvider = "openai" }, allowCloud: false);

        Assert.False(s.IsReady(SpeechKind.Stt, out string why));
        Assert.Contains("Cloud providers are off", why);
        Assert.False((await s.TranscribeAsync(Wav, CancellationToken.None)).Ok);
        Assert.False((await s.SynthesizeAsync("hi", CancellationToken.None)).Ok);
        Assert.Equal(0, _handler.Calls);
    }

    [Fact]
    public async Task Rejected_key_is_explained_with_the_providers_own_message()
    {
        _handler.Status = HttpStatusCode.Forbidden;
        _handler.Reply = """{"error":{"message":"Invalid API key","code":"invalid_api_key_error"}}""";
        SpeechService s = Service(new SpeechSettings { SttProvider = "sarvam" });

        SpeechResult r = await s.TranscribeAsync(Wav, CancellationToken.None);

        Assert.False(r.Ok);
        Assert.Contains("rejected the key", r.Message);
        Assert.Contains("Invalid API key", r.Message);
        Assert.DoesNotContain("test-key", r.Message);
    }

    [Fact]
    public void Long_text_is_split_at_sentence_ends_within_the_limit()
    {
        string text = string.Join(' ', Enumerable.Repeat("This is one sentence.", 300));
        List<string> parts = SpeechService.Chunk(text, 2500).ToList();

        Assert.True(parts.Count > 1);
        Assert.All(parts, p => Assert.True(p.Length <= 2500));
        Assert.All(parts, p => Assert.EndsWith(".", p));
        Assert.Equal(text.Replace(" ", ""), string.Concat(parts).Replace(" ", ""));
    }

    [Fact]
    public void Windows_voice_recording_is_a_valid_16khz_wav()
    {
        byte[] wav = SpeechService.RenderWithWindowsVoice("Relay test");
        Assert.True(SpeechService.IsWav(wav));
        Assert.Equal(16000, BitConverter.ToInt32(wav, 24));
        Assert.True(wav.Length > 16000, "expected at least half a second of audio");
    }

    [Fact]
    public void Clip_length_comes_from_the_wav_header_including_streamed_placeholder_sizes()
    {
        byte[] oneSecond = SpeechService.WavFromPcm16(new byte[32000], 16000);
        Assert.Equal(TimeSpan.FromSeconds(1), SpeechOutput.WavDuration(oneSecond));

        byte[] streamed = (byte[])oneSecond.Clone();
        BitConverter.GetBytes(uint.MaxValue).CopyTo(streamed, 40); // data size unknown while streaming
        Assert.Equal(TimeSpan.FromSeconds(1), SpeechOutput.WavDuration(streamed));

        Assert.Null(SpeechOutput.WavDuration("not audio at all, just text here....................."u8.ToArray()));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public string Reply { get; set; } = "{}";
        public byte[]? ReplyBytes { get; set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public int Calls { get; private set; }
        public string Uri { get; private set; } = "";
        public string Body { get; private set; } = "";
        public string? Authorization { get; private set; }
        public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Uri = request.RequestUri!.AbsoluteUri;
            Authorization = request.Headers.Authorization?.ToString();
            foreach (var h in request.Headers)
            {
                Headers[h.Key] = string.Join(",", h.Value);
            }
            Body = request.Content is null ? "" : Encoding.UTF8.GetString(await request.Content.ReadAsByteArrayAsync(ct));
            return new HttpResponseMessage(Status)
            {
                Content = ReplyBytes is { } b ? new ByteArrayContent(b) : new StringContent(Reply, Encoding.UTF8, "application/json"),
            };
        }
    }
}

public sealed class CloudTranscriptTrustTests
{
    [Theory]
    [InlineData("Open the calculator.", "open the calculator", 1f)]
    [InlineData("Close Word, please!", "close word please", 1f)]
    [InlineData("close word", "close chrome", 0f)] // recognizers disagree: read back before acting
    [InlineData("delete everything", "", 0f)]       // Windows rejected the utterance
    public void Cloud_transcripts_are_trusted_only_when_windows_agrees(string cloud, string windows, float expected) =>
        Assert.Equal(expected, Relay.Engine.Hosting.RelayHost.CloudConfidence(cloud, new HeardUtterance(windows, 0.9f)));

    [Fact]
    public void Untrusted_cloud_transcripts_fall_below_the_mis_hearing_threshold() =>
        Assert.True(Relay.Engine.Hosting.RelayHost.CloudConfidence("a", new HeardUtterance("b", 1f)) < Assistant.TrustedConfidence);
}

/// <summary>Real Windows speech on this machine: recognizer audio capture and interruptible playback.</summary>
public sealed class SpeechAudioTests
{
    [Fact]
    public async Task Recognizer_hands_over_the_utterance_audio_when_capturing()
    {
        byte[] wav = SpeechService.RenderWithWindowsVoice("open notepad");
        var stream = new MemoryStream(wav[44..]);
        using var input = new SpeechInput(["Notepad"],
            e => e.SetInputToAudioStream(stream, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono)))
        { CaptureAudio = true };
        input.Start();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        HeardUtterance heard = await input.Heard.ReadAsync(timeout.Token);

        Assert.NotNull(heard.Audio);
        Assert.True(SpeechService.IsWav(heard.Audio!));
        Assert.True(heard.Audio!.Length > 8000);
    }

    [Fact]
    public async Task Playback_stops_at_once_when_interrupted()
    {
        byte[] longClip = SpeechService.RenderWithWindowsVoice(string.Join(' ', Enumerable.Repeat("Relay is reading a long answer.", 8)));
        using var output = new SpeechOutput();

        Task<bool> playing = output.PlayAsync([longClip]);
        await Task.Delay(400);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        output.StopAll();
        bool finished = await playing.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.False(finished);
        Assert.True(sw.ElapsedMilliseconds < 1000, $"stop took {sw.ElapsedMilliseconds} ms");
    }
}
