using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Relay.Engine.Data;
using Relay.Engine.Providers;

namespace Relay.Engine.Speech;

/// <summary>Which half of speech a setting or call is about.</summary>
public enum SpeechKind { Stt, Tts }

/// <summary>Wire protocol of a speech provider.</summary>
public enum SpeechProtocol { Windows, OpenAi, Sarvam }

/// <summary>
/// A speech provider. <paramref name="KeyId"/> is the Credential Manager entry it uses, shared with
/// reasoning, so one OpenAI or Sarvam key covers chat, transcription and voice.
/// </summary>
public sealed record SpeechProviderInfo(
    string Id, string Name, SpeechProtocol Protocol, string BaseUrl, string KeyId,
    string SttModel, string TtsModel, string Voice, int MaxTtsChars);

/// <summary>The user's speech choices. Keys live in Credential Manager, never here.</summary>
public sealed record SpeechSettings
{
    public string SttProvider { get; init; } = "windows";
    public string? SttModel { get; init; }
    /// <summary>BCP-47 hint such as en-IN; empty lets the provider detect the language.</summary>
    public string? SttLanguage { get; init; }
    public string TtsProvider { get; init; } = "windows";
    public string? TtsModel { get; init; }
    public string? TtsVoice { get; init; }
    /// <summary>Sarvam voices need a language (default en-IN).</summary>
    public string? TtsLanguage { get; init; }
    /// <summary>Only for the "custom" OpenAI-compatible speech provider.</summary>
    public string? CustomBaseUrl { get; init; }
}

/// <summary>Result of a speech call, with a message fit to speak or show.</summary>
public sealed record SpeechResult(bool Ok, string Message, string? Text = null, IReadOnlyList<byte[]>? Audio = null);

/// <summary>
/// Cloud speech through documented REST APIs, used only when the user picks a cloud provider and
/// allows cloud (ADR-0002, ADR-0009). Windows speech stays the default and the fallback.
/// <list type="bullet">
/// <item>OpenAI-compatible: POST /audio/transcriptions (multipart) and POST /audio/speech (JSON, WAV back).</item>
/// <item>Sarvam: POST /speech-to-text (multipart, api-subscription-key) and POST /text-to-speech (JSON, base64 WAV in audios[]).</item>
/// </list>
/// </summary>
public sealed class SpeechService(HttpClient http, string settingsPath, Func<bool> allowCloud, Func<string, string?>? readKey = null, Func<string?>? freeUrl = null)
{
    public static IReadOnlyList<SpeechProviderInfo> Catalog { get; } =
    [
        new("windows", "Windows (on this computer)", SpeechProtocol.Windows, "", "", "", "", "", int.MaxValue),
        // OpenAI audio API: whisper-1 still works but is deprecated (shutdown announced for 2027-02-26),
        // so the default is the current transcription model. Any model id can be chosen.
        new("openai", "OpenAI", SpeechProtocol.OpenAi, "https://api.openai.com/v1", "openai",
            "gpt-transcribe", "gpt-4o-mini-tts", "alloy", 4096),
        new("sarvam", "Sarvam AI", SpeechProtocol.Sarvam, "https://api.sarvam.ai", "sarvam",
            "saaras:v4", "bulbul:v3", "shubh", 2500),
        // FreeLLMAPI: same address and key as its reasoning slot (the key is bound to that one address).
        new("freellmapi", "FreeLLMAPI", SpeechProtocol.OpenAi, "http://127.0.0.1:31415/v1", "freellmapi", "auto", "auto", "alloy", 4096),
        // Its own key, never the custom reasoning key: the speech address is typed separately, so
        // sharing a key would let it be sent to a server it wasn't saved for.
        new("custom", "Custom OpenAI-compatible", SpeechProtocol.OpenAi, "", "custom-speech",
            "whisper-1", "tts-1", "alloy", 4096),
    ];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static string DefaultSettingsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Relay", "speech.json");

    public SpeechSettings Settings { get; private set; } = Load(settingsPath);

    public static SpeechProviderInfo? Find(string? id) => Catalog.FirstOrDefault(p => p.Id == id);

    public void Save(SpeechSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(settings, Json));
        Settings = settings;
    }

    /// <summary>True when the user chose a cloud provider for this half of speech.</summary>
    public bool IsCloud(SpeechKind kind) => Provider(kind) is { Protocol: not SpeechProtocol.Windows };

    /// <summary>True when the chosen cloud provider can be called right now (key stored, cloud allowed).</summary>
    public bool IsReady(SpeechKind kind, out string reason)
    {
        SpeechProviderInfo? p = Provider(kind);
        if (p is null)
        {
            reason = "That speech provider isn't known.";
            return false;
        }
        if (p.Protocol == SpeechProtocol.Windows)
        {
            reason = string.Empty;
            return true;
        }
        if (Key(p) is null)
        {
            reason = $"Add your {p.Name} key in API setup.";
            return false;
        }
        return TryEndpoint(p, out _, out reason);
    }

    /// <summary>Turn one spoken utterance (WAV) into text.</summary>
    public async Task<SpeechResult> TranscribeAsync(byte[] wav, CancellationToken ct)
    {
        SpeechProviderInfo? p = Provider(SpeechKind.Stt);
        if (p is null || p.Protocol == SpeechProtocol.Windows)
        {
            return new SpeechResult(false, "Speech to text is set to Windows.");
        }
        if (!IsReady(SpeechKind.Stt, out string why) || !TryEndpoint(p, out Uri? baseUri, out why))
        {
            return new SpeechResult(false, why);
        }
        string key = Key(p)!;
        string model = Pick(Settings.SttModel, p.SttModel);
        string? language = string.IsNullOrWhiteSpace(Settings.SttLanguage) ? null : Settings.SttLanguage.Trim();

        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(wav);
        file.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        form.Add(file, "file", "utterance.wav");
        form.Add(new StringContent(model), "model");
        HttpRequestMessage req;
        if (p.Protocol == SpeechProtocol.Sarvam)
        {
            form.Add(new StringContent("transcribe"), "mode");
            form.Add(new StringContent(language ?? "unknown"), "language_code");
            req = new HttpRequestMessage(HttpMethod.Post, EndpointPolicy.Combine(baseUri!, "speech-to-text")) { Content = form };
        }
        else
        {
            form.Add(new StringContent("json"), "response_format");
            if (language is not null)
            {
                form.Add(new StringContent(language.Split('-')[0].ToLowerInvariant()), "language"); // ISO-639-1
            }
            req = new HttpRequestMessage(HttpMethod.Post, EndpointPolicy.Combine(baseUri!, "audio/transcriptions")) { Content = form };
        }
        Authorize(req, p, key);
        using (req)
        {
            return await SendAsync(p, req, async res =>
            {
                JsonNode? body = await res.Content.ReadFromJsonAsync<JsonNode>(ct);
                string text = (p.Protocol == SpeechProtocol.Sarvam ? body?["transcript"] : body?["text"])?.GetValue<string>()?.Trim() ?? string.Empty;
                return new SpeechResult(true, text.Length == 0 ? "Nothing was heard." : "Transcribed.", text);
            }, ct);
        }
    }

    /// <summary>Turn text into one or more WAV clips (long text is split at sentence ends).</summary>
    public async Task<SpeechResult> SynthesizeAsync(string text, CancellationToken ct)
    {
        SpeechProviderInfo? p = Provider(SpeechKind.Tts);
        if (p is null || p.Protocol == SpeechProtocol.Windows)
        {
            return new SpeechResult(false, "The voice is set to Windows.");
        }
        if (!IsReady(SpeechKind.Tts, out string why) || !TryEndpoint(p, out Uri? baseUri, out why))
        {
            return new SpeechResult(false, why);
        }
        string key = Key(p)!;
        var clips = new List<byte[]>();
        foreach (string part in Chunk(text, p.MaxTtsChars))
        {
            using HttpRequestMessage req = p.Protocol == SpeechProtocol.Sarvam
                ? new HttpRequestMessage(HttpMethod.Post, EndpointPolicy.Combine(baseUri!, "text-to-speech"))
                {
                    Content = JsonContent.Create(new JsonObject
                    {
                        ["text"] = part,
                        ["language_code"] = Pick(Settings.TtsLanguage, "en-IN"),
                        ["model"] = Pick(Settings.TtsModel, p.TtsModel),
                        ["speaker"] = Pick(Settings.TtsVoice, p.Voice),
                        ["output_audio_codec"] = "wav",
                    }),
                }
                : new HttpRequestMessage(HttpMethod.Post, EndpointPolicy.Combine(baseUri!, "audio/speech"))
                {
                    Content = JsonContent.Create(new JsonObject
                    {
                        ["model"] = Pick(Settings.TtsModel, p.TtsModel),
                        ["input"] = part,
                        ["voice"] = Pick(Settings.TtsVoice, p.Voice),
                        ["response_format"] = "wav",
                    }),
                };
            Authorize(req, p, key);
            SpeechResult r = await SendAsync(p, req, async res =>
            {
                if (p.Protocol == SpeechProtocol.Sarvam)
                {
                    JsonNode? body = await res.Content.ReadFromJsonAsync<JsonNode>(ct);
                    foreach (JsonNode? a in body?["audios"] as JsonArray ?? [])
                    {
                        if (a?.GetValue<string>() is { Length: > 0 } b64)
                        {
                            clips.Add(Convert.FromBase64String(b64));
                        }
                    }
                }
                else
                {
                    clips.Add(await res.Content.ReadAsByteArrayAsync(ct));
                }
                return new SpeechResult(true, "ok");
            }, ct);
            if (!r.Ok)
            {
                return r;
            }
        }
        return clips.Count > 0 && clips.All(IsWav)
            ? new SpeechResult(true, $"{p.Name} voice ready.", Audio: clips)
            : new SpeechResult(false, $"{p.Name} sent audio Relay can't play.");
    }

    /// <summary>
    /// Real round trip: synthesize a test sentence with the cloud voice (or record one with the
    /// Windows voice for transcription) and send it to the provider.
    /// </summary>
    public async Task<SpeechResult> TestAsync(SpeechKind kind, CancellationToken ct)
    {
        if (!IsCloud(kind))
        {
            return new SpeechResult(true, kind == SpeechKind.Stt ? "Speech to text uses Windows on this computer." : "The voice is the Windows voice on this computer.");
        }
        if (kind == SpeechKind.Tts)
        {
            return await SynthesizeAsync("Relay's voice is connected.", ct);
        }
        const string phrase = "Open the calculator and tell me the time.";
        byte[] recording = RenderWithWindowsVoice(phrase);
        // Same path as live listening: the Windows recognizer finds the utterance and hands over its audio.
        byte[]? captured = await CaptureThroughRecognizerAsync(recording, ct);
        SpeechResult r = await TranscribeAsync(captured ?? recording, ct);
        string via = captured is null ? "a recording" : "the recognizer's capture of a recording";
        return r.Ok ? r with { Message = $"Sent {via} of “{phrase}” and heard back “{r.Text}”." } : r;
    }

    private static async Task<byte[]?> CaptureThroughRecognizerAsync(byte[] wav, CancellationToken ct)
    {
        var stream = new MemoryStream(wav, 44, wav.Length - 44, writable: false);
        using var input = new SpeechInput([], e => e.SetInputToAudioStream(stream,
            new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono))) { CaptureAudio = true };
        input.Start();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            return (await input.Heard.ReadAsync(timeout.Token)).Audio;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>A 16 kHz mono WAV of <paramref name="text"/> spoken by the offline Windows voice.</summary>
    public static byte[] RenderWithWindowsVoice(string text)
    {
        using var synth = new SpeechSynthesizer();
        using var ms = new MemoryStream();
        synth.SetOutputToAudioStream(ms, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
        synth.Speak(text);
        synth.SetOutputToNull();
        return WavFromPcm16(ms.ToArray(), 16000);
    }

    internal static byte[] WavFromPcm16(byte[] pcm, int sampleRate)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, Encoding.ASCII);
        w.Write("RIFF"u8);
        w.Write(36 + pcm.Length);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(sampleRate);
        w.Write(sampleRate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(pcm.Length);
        w.Write(pcm);
        w.Flush();
        return ms.ToArray();
    }

    internal static bool IsWav(byte[] b) => b.Length > 12 && b.AsSpan(0, 4).SequenceEqual("RIFF"u8) && b.AsSpan(8, 4).SequenceEqual("WAVE"u8);

    /// <summary>Split text into pieces no longer than <paramref name="max"/>, preferring sentence ends.</summary>
    internal static IEnumerable<string> Chunk(string text, int max)
    {
        text = text.Trim();
        while (text.Length > max)
        {
            int cut = text.LastIndexOfAny(['.', '!', '?', '\n'], max - 1);
            if (cut < max / 2)
            {
                cut = text.LastIndexOf(' ', max - 1);
            }
            if (cut <= 0)
            {
                cut = max - 1;
            }
            yield return text[..(cut + 1)].Trim();
            text = text[(cut + 1)..].Trim();
        }
        if (text.Length > 0)
        {
            yield return text;
        }
    }

    private string? Key(SpeechProviderInfo p) => (readKey ?? CredentialStore.Read)(p.KeyId);

    private SpeechProviderInfo? Provider(SpeechKind kind) => Find(kind == SpeechKind.Stt ? Settings.SttProvider : Settings.TtsProvider);

    private bool TryEndpoint(SpeechProviderInfo p, out Uri? baseUri, out string reason) =>
        EndpointPolicy.TryResolve(p.Id switch
        {
            "custom" => Settings.CustomBaseUrl,
            "freellmapi" => freeUrl?.Invoke() is { Length: > 0 } u ? u : p.BaseUrl,
            _ => p.BaseUrl,
        }, allowCloud(), out baseUri, out reason);

    private static string Pick(string? chosen, string fallback) => string.IsNullOrWhiteSpace(chosen) ? fallback : chosen.Trim();

    private static void Authorize(HttpRequestMessage req, SpeechProviderInfo p, string key)
    {
        if (p.Protocol == SpeechProtocol.Sarvam)
        {
            req.Headers.Add("api-subscription-key", key);
        }
        else
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }
    }

    private async Task<SpeechResult> SendAsync(SpeechProviderInfo p, HttpRequestMessage req, Func<HttpResponseMessage, Task<SpeechResult>> read, CancellationToken ct)
    {
        try
        {
            using HttpResponseMessage res = await http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                return new SpeechResult(false, Explain((int)res.StatusCode, p, await ErrorDetailAsync(res, ct)));
            }
            return await read(res);
        }
        catch (HttpRequestException e)
        {
            return new SpeechResult(false, $"Couldn't reach {p.Name}: {e.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new SpeechResult(false, $"{p.Name} took too long to answer.");
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException)
        {
            return new SpeechResult(false, $"{p.Name} sent an answer Relay couldn't read.");
        }
    }

    /// <summary>The provider's own error message (both APIs return error.message), never the request.</summary>
    private static async Task<string?> ErrorDetailAsync(HttpResponseMessage res, CancellationToken ct)
    {
        try
        {
            JsonNode? body = JsonNode.Parse(await res.Content.ReadAsStringAsync(ct));
            string? message = body?["error"]?["message"]?.GetValue<string>();
            return message is { Length: > 0 } ? (message.Length > 160 ? message[..160] + "…" : message) : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string Explain(int status, SpeechProviderInfo p, string? detail)
    {
        string head = status switch
        {
            401 or 403 => $"{p.Name} rejected the key. Check it in API setup.",
            402 => $"{p.Name} says the account has no credits.",
            404 => $"{p.Name} doesn't recognise that model or address.",
            429 => $"{p.Name} says you're over your limit right now.",
            >= 500 => $"{p.Name} is having problems right now.",
            _ => $"{p.Name} answered with error {status}.",
        };
        return detail is null ? head : $"{head} ({detail})";
    }

    private static SpeechSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<SpeechSettings>(File.ReadAllText(path), Json) ?? new() : new();
        }
        catch (JsonException)
        {
            return new(); // a corrupt file must not stop Relay from starting
        }
    }

    public static string Describe(SpeechSettings s) => string.Create(CultureInfo.InvariantCulture,
        $"speech to text: {Find(s.SttProvider)?.Name ?? s.SttProvider}{(s.SttModel is { Length: > 0 } m ? $" ({m})" : "")}; " +
        $"voice: {Find(s.TtsProvider)?.Name ?? s.TtsProvider}{(s.TtsVoice is { Length: > 0 } v ? $" ({v})" : "")}");
}
