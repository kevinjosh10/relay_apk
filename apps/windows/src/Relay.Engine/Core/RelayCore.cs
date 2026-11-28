using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Relay.Engine.Core;

/// <summary>
/// Managed wrapper over relay-core's C ABI (ADR-0003): JSON request in, JSON response out.
/// Thread-safe: the Rust side is stateless.
/// </summary>
public sealed partial class RelayCore
{
    public const uint ExpectedAbi = 1;

    private static partial class Native
    {
        [LibraryImport("relay_core")]
        internal static partial uint relay_core_abi_version();

        [LibraryImport("relay_core", StringMarshalling = StringMarshalling.Utf8)]
        internal static partial IntPtr relay_core_call(string request);

        [LibraryImport("relay_core")]
        internal static partial void relay_core_free(IntPtr response);
    }

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        AllowOutOfOrderMetadataProperties = true,
    };

    public RelayCore()
    {
        uint abi = Native.relay_core_abi_version();
        if (abi != ExpectedAbi)
        {
            throw new InvalidOperationException($"relay_core.dll ABI {abi} does not match the expected ABI {ExpectedAbi}.");
        }
    }

    /// <summary>Send one request object; returns the <c>result</c> node or throws <see cref="RelayCoreException"/>.</summary>
    public JsonNode Call(JsonObject request)
    {
        IntPtr ptr = Native.relay_core_call(request.ToJsonString());
        if (ptr == IntPtr.Zero)
        {
            throw new RelayCoreException("null_response", "relay-core returned no response");
        }
        string text;
        try
        {
            text = Marshal.PtrToStringUTF8(ptr) ?? throw new RelayCoreException("bad_utf8", "unreadable response");
        }
        finally
        {
            Native.relay_core_free(ptr);
        }
        JsonNode response = JsonNode.Parse(text) ?? throw new RelayCoreException("bad_json", text);
        if (response["ok"]?.GetValue<bool>() == true)
        {
            return response["result"]!;
        }
        throw new RelayCoreException(
            response["error"]?["code"]?.GetValue<string>() ?? "unknown",
            response["error"]?["message"]?.GetValue<string>() ?? text);
    }

    public PlanResult Plan(string utterance, bool isFinal, Autonomy autonomy)
    {
        JsonNode result = Call(new JsonObject
        {
            ["op"] = "plan",
            ["utterance"] = utterance,
            ["final"] = isFinal,
            ["autonomy"] = autonomy.ToString().ToLowerInvariant(),
        });
        return result.Deserialize<PlanResult>(Json) ?? throw new RelayCoreException("bad_json", "empty plan");
    }

    /// <summary>Validate and authorize actions a model proposed. The model never decides; this does.</summary>
    public DecideResult Decide(JsonArray actions, bool isFinal, Autonomy autonomy)
    {
        JsonNode result = Call(new JsonObject
        {
            ["op"] = "decide",
            ["actions"] = actions,
            ["final"] = isFinal,
            ["autonomy"] = autonomy.ToString().ToLowerInvariant(),
        });
        return result.Deserialize<DecideResult>(Json) ?? throw new RelayCoreException("bad_json", "empty decision");
    }

    public IReadOnlyList<NameMatch> ResolveName(string spoken, IEnumerable<string> candidates, int limit = 3)
    {
        var list = new JsonArray();
        foreach (string c in candidates)
        {
            list.Add(c);
        }
        JsonNode result = Call(new JsonObject { ["op"] = "resolve_name", ["spoken"] = spoken, ["candidates"] = list, ["limit"] = limit });
        return result.Deserialize<List<NameMatch>>(Json) ?? [];
    }

    public VoiceSession VoiceStep(VoiceSession session, JsonObject voiceEvent)
    {
        JsonNode result = Call(new JsonObject
        {
            ["op"] = "voice_step",
            ["session"] = JsonSerializer.SerializeToNode(session, Json),
            ["event"] = voiceEvent,
        });
        return result.Deserialize<VoiceSession>(Json) ?? throw new RelayCoreException("bad_json", "empty session");
    }
}

public sealed class RelayCoreException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
