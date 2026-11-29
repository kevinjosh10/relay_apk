using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Relay.Engine.Data;

namespace Relay.Engine.Providers;

/// <summary>Wire protocol a reasoning provider speaks.</summary>
public enum ReasoningProtocol { OpenAiCompatible, Anthropic }

/// <summary>
/// A reasoning provider Relay knows how to call. Model ids are listed from the provider; only a
/// provider without a model-list endpoint carries <paramref name="DocumentedModels"/>, copied from
/// its API reference, and its connection test is a real one-token chat call instead.
/// </summary>
public sealed record ProviderInfo(
    string Id, string Name, ReasoningProtocol Protocol, string BaseUrl, bool NeedsKey, bool IsLocal,
    IReadOnlyList<string>? DocumentedModels = null);

/// <summary>The user's choice for answering questions. Keys live in Credential Manager, never here.</summary>
public sealed record ReasoningSettings
{
    public string? ProviderId { get; init; }
    public string? Model { get; init; }
    /// <summary>Only for the "custom" provider.</summary>
    public string? CustomBaseUrl { get; init; }
    /// <summary>FreeLLMAPI address (default: its desktop app on this computer). Used for its reasoning and speech.</summary>
    public string? FreeUrl { get; init; }
    /// <summary>Off by default (ADR-0002): with it off, only providers on this computer may be used.</summary>
    public bool AllowCloud { get; init; }
}

/// <summary>Result of a provider call, with a message fit to speak or show.</summary>
public sealed record ProviderResult(bool Ok, string Message, IReadOnlyList<string> Models);

/// <summary>
/// Reasoning providers through their documented HTTP APIs. Reasoning is cloud-only (ADR-0009):
/// Relay runs no language model of its own. Two protocols cover the list: OpenAI-compatible chat
/// completions (OpenAI, Groq, OpenRouter, DeepSeek, Cerebras, Gemini's OpenAI endpoint, Sarvam,
/// custom gateways) and Anthropic Messages.
/// </summary>
public sealed class ReasoningService(HttpClient http, string settingsPath)
{
    public static IReadOnlyList<ProviderInfo> Catalog { get; } =
    [
        new("openai", "OpenAI", ReasoningProtocol.OpenAiCompatible, "https://api.openai.com/v1", true, false),
        new("anthropic", "Anthropic", ReasoningProtocol.Anthropic, "https://api.anthropic.com/v1", true, false),
        new("gemini", "Google Gemini", ReasoningProtocol.OpenAiCompatible, "https://generativelanguage.googleapis.com/v1beta/openai", true, false),
        new("groq", "Groq", ReasoningProtocol.OpenAiCompatible, "https://api.groq.com/openai/v1", true, false),
        new("openrouter", "OpenRouter", ReasoningProtocol.OpenAiCompatible, "https://openrouter.ai/api/v1", true, false),
        new("deepseek", "DeepSeek", ReasoningProtocol.OpenAiCompatible, "https://api.deepseek.com/v1", true, false),
        new("cerebras", "Cerebras", ReasoningProtocol.OpenAiCompatible, "https://api.cerebras.ai/v1", true, false),
        // Sarvam chat completions v2 (docs.sarvam.ai/api-reference/chat/chat-completions-v2). No
        // model-list endpoint is documented, so the documented, generally available ids are used.
        new("sarvam", "Sarvam AI", ReasoningProtocol.OpenAiCompatible, "https://api.sarvam.ai/v2", true, false,
            ["sarvam-105b", "sarvam-105b-conversations", "glm5.3", "glm5.3-flash", "gemma4"]),
        // FreeLLMAPI (github.com/tashfeenahmed/freellmapi): self-hosted router over many free model providers;
        // OpenAI-compatible /v1 with one bearer key; model "auto" (or "auto:smart") lets it pick.
        new("freellmapi", "FreeLLMAPI (free models)", ReasoningProtocol.OpenAiCompatible, "http://127.0.0.1:31415/v1", true, false),
        new("custom", "Custom OpenAI-compatible", ReasoningProtocol.OpenAiCompatible, "", true, false),
    ];

    private const string SpokenAnswerPrompt =
        "You are Relay, a voice assistant. Answer in at most two short sentences that sound natural when spoken aloud. " +
        "Plain text only: no markdown, lists or links. If you are not sure, say so briefly.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static string DefaultSettingsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Relay", "reasoning.json");

    public ReasoningSettings Settings { get; private set; } = Load(settingsPath);

    public void Save(ReasoningSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(settings, Json));
        Settings = settings;
    }

    public static ProviderInfo? Find(string? id) => Catalog.FirstOrDefault(p => p.Id == id);

    /// <summary>True when a provider and model are chosen and, if needed, a key is stored.</summary>
    public bool IsConfigured(out string reason)
    {
        ProviderInfo? p = Find(Settings.ProviderId);
        if (p is null)
        {
            reason = "No reasoning provider is set up.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(Settings.Model))
        {
            reason = $"Choose a {p.Name} model in API setup.";
            return false;
        }
        if (p.NeedsKey && !CredentialStore.Exists(p.Id))
        {
            reason = $"Add your {p.Name} key in API setup.";
            return false;
        }
        if (!TryGetEndpoint(p, Settings, out _, out reason))
        {
            return false;
        }
        reason = string.Empty;
        return true;
    }

    /// <summary>List the provider's models with the stored key. Doubles as the connection test.</summary>
    public async Task<ProviderResult> TestAsync(string providerId, string? customBaseUrl, CancellationToken ct)
    {
        ProviderInfo p = Find(providerId) ?? throw new ArgumentException($"Unknown provider {providerId}");
        if (!TryGetEndpoint(p, Settings with { CustomBaseUrl = customBaseUrl }, out Uri? baseUri, out string why))
        {
            return new ProviderResult(false, why, []);
        }
        string? key = p.NeedsKey ? CredentialStore.Read(p.Id) : null;
        if (p.NeedsKey && key is null)
        {
            return new ProviderResult(false, $"Add your {p.Name} key first.", []);
        }
        if (p.DocumentedModels is { Count: > 0 } documented)
        {
            return await PingAsync(p, baseUri!, key, documented, ct);
        }
        using var req = new HttpRequestMessage(HttpMethod.Get, Combine(baseUri!, "models"));
        Authorize(req, p, key);
        try
        {
            using HttpResponseMessage res = await http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                return new ProviderResult(false, Explain(res.StatusCode, p), []);
            }
            JsonNode? body = await res.Content.ReadFromJsonAsync<JsonNode>(ct);
            List<string> models = (body?["data"] as JsonArray ?? body?["models"] as JsonArray ?? [])
                .Select(m => m?["id"]?.GetValue<string>() ?? m?["name"]?.GetValue<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id!)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new ProviderResult(true, $"Connected to {p.Name}. {models.Count} models available.", models);
        }
        catch (HttpRequestException e)
        {
            return new ProviderResult(false, p.IsLocal ? $"{p.Name} isn't running on this computer." : $"Couldn't reach {p.Name}: {e.Message}", []);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ProviderResult(false, $"{p.Name} took too long to answer.", []);
        }
    }

    private async Task<ProviderResult> PingAsync(ProviderInfo p, Uri baseUri, string? key, IReadOnlyList<string> models, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, Combine(baseUri, "chat/completions"))
        {
            Content = JsonContent.Create(new JsonObject
            {
                ["model"] = models[0],
                ["max_tokens"] = 16,
                ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = "Reply with: ok" }),
            }),
        };
        Authorize(req, p, key);
        try
        {
            using HttpResponseMessage res = await http.SendAsync(req, ct);
            return res.IsSuccessStatusCode
                ? new ProviderResult(true, $"Connected to {p.Name} ({models[0]} answered). Models from its API reference:", models)
                : new ProviderResult(false, Explain(res.StatusCode, p), []);
        }
        catch (HttpRequestException e)
        {
            return new ProviderResult(false, $"Couldn't reach {p.Name}: {e.Message}", []);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ProviderResult(false, $"{p.Name} took too long to answer.", []);
        }
    }

    /// <summary>Answer a spoken question in one or two sentences.</summary>
    public Task<ProviderResult> AskAsync(string question, CancellationToken ct) => ChatAsync(SpokenAnswerPrompt, question, 300, ct);

    /// <summary>One system + user exchange with the configured provider; returns the text reply.</summary>
    public async Task<ProviderResult> ChatAsync(string system, string user, int maxTokens, CancellationToken ct)
    {
        if (!IsConfigured(out string reason))
        {
            return new ProviderResult(false, reason, []);
        }
        ProviderInfo p = Find(Settings.ProviderId)!;
        TryGetEndpoint(p, Settings, out Uri? baseUri, out _);
        if (p.Id == "sarvam")
        {
            maxTokens = Math.Max(maxTokens, 1024); // Sarvam counts reasoning tokens inside max_tokens
        }
        string? key = p.NeedsKey ? CredentialStore.Read(p.Id) : null;

        using HttpRequestMessage req = p.Protocol == ReasoningProtocol.Anthropic
            ? new HttpRequestMessage(HttpMethod.Post, Combine(baseUri!, "messages"))
            {
                Content = JsonContent.Create(new JsonObject
                {
                    ["model"] = Settings.Model,
                    ["max_tokens"] = maxTokens,
                    ["system"] = system,
                    ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = user }),
                }),
            }
            : new HttpRequestMessage(HttpMethod.Post, Combine(baseUri!, "chat/completions"))
            {
                Content = JsonContent.Create(new JsonObject
                {
                    ["model"] = Settings.Model,
                    ["max_tokens"] = maxTokens,
                    ["messages"] = new JsonArray(
                        new JsonObject { ["role"] = "system", ["content"] = system },
                        new JsonObject { ["role"] = "user", ["content"] = user }),
                }),
            };
        Authorize(req, p, key);
        try
        {
            using HttpResponseMessage res = await http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                return new ProviderResult(false, Explain(res.StatusCode, p), []);
            }
            JsonNode? body = await res.Content.ReadFromJsonAsync<JsonNode>(ct);
            string? text = p.Protocol == ReasoningProtocol.Anthropic
                ? body?["content"]?[0]?["text"]?.GetValue<string>()
                : body?["choices"]?[0]?["message"]?["content"]?.GetValue<string>();
            return string.IsNullOrWhiteSpace(text)
                ? new ProviderResult(false, $"{p.Name} sent an empty answer.", [])
                : new ProviderResult(true, text.Trim(), []);
        }
        catch (HttpRequestException e)
        {
            return new ProviderResult(false, p.IsLocal ? $"{p.Name} isn't running on this computer." : $"Couldn't reach {p.Name}: {e.Message}", []);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return new ProviderResult(false, $"{p.Name} took too long to answer.", []);
        }
    }

    /// <summary>
    /// Resolve the base URL and apply the privacy and safety rules: cloud providers only when the
    /// user allowed cloud; custom endpoints must use HTTPS unless they point at this computer.
    /// </summary>
    internal static bool TryGetEndpoint(ProviderInfo p, ReasoningSettings s, out Uri? baseUri, out string reason) =>
        EndpointPolicy.TryResolve(p.Id switch
        {
            "custom" => s.CustomBaseUrl,
            "freellmapi" => string.IsNullOrWhiteSpace(s.FreeUrl) ? p.BaseUrl : s.FreeUrl,
            _ => p.BaseUrl,
        }, s.AllowCloud, out baseUri, out reason);

    private static Uri Combine(Uri baseUri, string path) => EndpointPolicy.Combine(baseUri, path);

    private static void Authorize(HttpRequestMessage req, ProviderInfo p, string? key)
    {
        if (key is null)
        {
            return;
        }
        if (p.Protocol == ReasoningProtocol.Anthropic)
        {
            req.Headers.Add("x-api-key", key);
            req.Headers.Add("anthropic-version", "2023-06-01");
        }
        else
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            if (p.Id == "sarvam")
            {
                req.Headers.Add("api-subscription-key", key); // Sarvam's documented header
            }
        }
    }

    private static string Explain(System.Net.HttpStatusCode status, ProviderInfo p) => (int)status switch
    {
        401 or 403 => $"{p.Name} rejected the key. Check it in API setup.",
        404 => $"{p.Name} doesn't recognise that model or address.",
        429 => $"{p.Name} says you're over your limit right now.",
        >= 500 => $"{p.Name} is having problems right now.",
        _ => $"{p.Name} answered with error {(int)status}.",
    };

    private static ReasoningSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<ReasoningSettings>(File.ReadAllText(path), Json) ?? new() : new();
        }
        catch (JsonException)
        {
            return new(); // a corrupt file must not stop Relay from starting
        }
    }
}
