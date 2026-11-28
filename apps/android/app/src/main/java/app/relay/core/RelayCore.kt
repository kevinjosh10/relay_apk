package app.relay.core

import org.json.JSONArray
import org.json.JSONObject

/** JNI entry points (src/main/cpp/relay_jni.c). UTF-8 bytes in, UTF-8 bytes out. */
internal object RelayCoreNative {
    @JvmStatic external fun abiVersion(): Int
    @JvmStatic external fun call(request: ByteArray): ByteArray?

    /** Null when loaded; otherwise why the native core is missing from this build. */
    val loadError: String? = try {
        System.loadLibrary("relay_jni")
        null
    } catch (e: UnsatisfiedLinkError) {
        "Relay's core library is missing from this build (${e.message})."
    }
}

class RelayCoreException(val code: String, message: String) : Exception(message)

enum class Autonomy(val wire: String) { Guide("guide"), Assist("assist"), Delegate("delegate") }

/** Transport for relay-core JSON calls; the JNI bridge in the app, a fake-free direct handler is not needed in tests. */
fun interface CoreTransport {
    fun call(requestJson: String): String
}

/**
 * relay-core: parsing, policy, validation of model proposals and the voice state machine — the
 * same Rust code the Windows and macOS apps use (ADR-0003). Every call is a JSON request.
 */
class RelayCore(private val transport: CoreTransport = JniTransport) {

    object JniTransport : CoreTransport {
        override fun call(requestJson: String): String {
            RelayCoreNative.loadError?.let { throw RelayCoreException("not_loaded", it) }
            val out = RelayCoreNative.call(requestJson.toByteArray(Charsets.UTF_8))
                ?: throw RelayCoreException("null_response", "relay-core returned nothing")
            return String(out, Charsets.UTF_8)
        }
    }

    fun abiVersion(): Int = RelayCoreNative.abiVersion()

    fun plan(utterance: String, isFinal: Boolean, autonomy: Autonomy): PlanResult {
        val r = request(JSONObject().put("op", "plan").put("utterance", utterance).put("final", isFinal).put("autonomy", autonomy.wire))
        return PlanResult(
            utterance = r.getString("utterance"),
            steps = Models.steps(r.getJSONArray("steps")),
            unresolved = Models.strings(r.optJSONArray("unresolved")),
            needsConfirmation = r.optBoolean("needs_confirmation"),
        )
    }

    /** Validate and authorize model-proposed actions (untrusted JSON objects). */
    fun decide(actions: JSONArray, isFinal: Boolean, autonomy: Autonomy): DecideResult {
        val r = request(JSONObject().put("op", "decide").put("actions", actions).put("final", isFinal).put("autonomy", autonomy.wire))
        return DecideResult(Models.steps(r.getJSONArray("steps")), Models.strings(r.optJSONArray("rejected")), r.optBoolean("needs_confirmation"))
    }

    fun resolveName(spoken: String, candidates: List<String>, limit: Int = 3): List<NameMatch> {
        val r = requestArray(JSONObject().put("op", "resolve_name").put("spoken", spoken).put("candidates", JSONArray(candidates)).put("limit", limit))
        return (0 until r.length()).map { i -> r.getJSONObject(i).let { NameMatch(it.getString("candidate"), it.getDouble("score").toFloat()) } }
    }

    fun voiceStep(session: VoiceSession, event: JSONObject): VoiceSession {
        val r = request(JSONObject().put("op", "voice_step").put("session", session.toJson()).put("event", event))
        return VoiceSession(r.getString("state"), r.optBoolean("always_on"))
    }

    private fun raw(req: JSONObject): Any {
        val response = JSONObject(transport.call(req.toString()))
        if (!response.optBoolean("ok")) {
            val e = response.optJSONObject("error")
            throw RelayCoreException(e?.optString("code") ?: "unknown", e?.optString("message") ?: "relay-core error")
        }
        return response.get("result")
    }

    private fun request(req: JSONObject): JSONObject = raw(req) as JSONObject
    private fun requestArray(req: JSONObject): JSONArray = raw(req) as JSONArray
}
