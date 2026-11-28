package app.relay.providers

import app.relay.data.ReasoningSettings
import app.relay.net.EndpointPolicy
import app.relay.net.HttpRequest
import app.relay.net.HttpResponse
import app.relay.net.HttpTransport
import org.json.JSONArray
import org.json.JSONObject
import java.io.IOException

enum class ReasoningProtocol { OpenAiCompatible, Anthropic }

/** A reasoning provider (cloud only, ADR-0009). Models are listed from the provider, except where it has no list endpoint. */
data class ProviderInfo(
    val id: String,
    val name: String,
    val protocol: ReasoningProtocol,
    val baseUrl: String,
    val documentedModels: List<String>? = null,
)

data class ProviderResult(val ok: Boolean, val message: String, val models: List<String> = emptyList())

/**
 * Reasoning through documented HTTP APIs: OpenAI-compatible chat completions (OpenAI, Gemini's
 * OpenAI endpoint, Groq, OpenRouter, DeepSeek, Cerebras, Sarvam v2, custom gateways) and
 * Anthropic Messages. Mirrors apps/windows ReasoningService.
 */
class ReasoningService(
    private val http: HttpTransport,
    private val settings: () -> ReasoningSettings,
    private val readKey: (String) -> String?,
) {
    companion object {
        val Catalog = listOf(
            ProviderInfo("openai", "OpenAI", ReasoningProtocol.OpenAiCompatible, "https://api.openai.com/v1"),
            ProviderInfo("anthropic", "Anthropic", ReasoningProtocol.Anthropic, "https://api.anthropic.com/v1"),
            ProviderInfo("gemini", "Google Gemini", ReasoningProtocol.OpenAiCompatible, "https://generativelanguage.googleapis.com/v1beta/openai"),
            ProviderInfo("groq", "Groq", ReasoningProtocol.OpenAiCompatible, "https://api.groq.com/openai/v1"),
            ProviderInfo("openrouter", "OpenRouter", ReasoningProtocol.OpenAiCompatible, "https://openrouter.ai/api/v1"),
            ProviderInfo("deepseek", "DeepSeek", ReasoningProtocol.OpenAiCompatible, "https://api.deepseek.com/v1"),
            ProviderInfo("cerebras", "Cerebras", ReasoningProtocol.OpenAiCompatible, "https://api.cerebras.ai/v1"),
            // docs.sarvam.ai/api-reference/chat/chat-completions-v2 — no model-list endpoint documented.
            ProviderInfo("sarvam", "Sarvam AI", ReasoningProtocol.OpenAiCompatible, "https://api.sarvam.ai/v2",
                listOf("sarvam-105b", "sarvam-105b-conversations", "glm5.3", "glm5.3-flash", "gemma4")),
            // FreeLLMAPI (github.com/tashfeenahmed/freellmapi): self-hosted router over many free model
            // providers; OpenAI-compatible /v1 with one bearer key; model "auto" lets it pick.
            ProviderInfo("freellmapi", "FreeLLMAPI (free models)", ReasoningProtocol.OpenAiCompatible, ""),
            ProviderInfo("custom", "Custom OpenAI-compatible", ReasoningProtocol.OpenAiCompatible, ""),
        )

        fun find(id: String?) = Catalog.firstOrNull { it.id == id }

        const val SPOKEN_ANSWER_PROMPT =
            "You are Relay, a voice assistant. Answer in at most two short sentences that sound natural when spoken aloud. " +
                "Plain text only: no markdown, lists or links. If you are not sure, say so briefly."
    }

    fun isConfigured(): Pair<Boolean, String> {
        val s = settings()
        val p = find(s.providerId) ?: return false to "No reasoning provider is set up."
        if (s.model.isNullOrBlank()) return false to "Choose a ${p.name} model in API setup."
        if (readKey(p.id) == null) return false to "Add your ${p.name} key in API setup."
        return when (val e = endpoint(p, s)) {
            is EndpointPolicy.Result.Refused -> false to e.reason
            is EndpointPolicy.Result.Ok -> true to ""
        }
    }

    /** Lists models with the stored key (a real call). Providers without a list are pinged with one token. */
    fun test(providerId: String, customBaseUrl: String?): ProviderResult {
        val p = find(providerId) ?: return ProviderResult(false, "Unknown provider.")
        val base = when (val e = endpoint(p, settings().let { if (p.id == "custom") it.copy(customBaseUrl = customBaseUrl) else it })) {
            is EndpointPolicy.Result.Refused -> return ProviderResult(false, e.reason)
            is EndpointPolicy.Result.Ok -> e.base
        }
        val key = readKey(p.id) ?: return ProviderResult(false, "Add your ${p.name} key first.")
        return guarded(p) {
            p.documentedModels?.let { models ->
                val res = http.send(chatRequest(p, base, key, models[0], null, "Reply with: ok", 16))
                return@guarded if (res.ok) ProviderResult(true, "Connected to ${p.name} (${models[0]} answered). Models from its API reference:", models)
                else ProviderResult(false, explain(res, p))
            }
            val res = http.send(HttpRequest("GET", EndpointPolicy.join(base, "models"), headers(p, key)))
            if (!res.ok) return@guarded ProviderResult(false, explain(res, p))
            val body = JSONObject(res.text())
            val list = body.optJSONArray("data") ?: body.optJSONArray("models") ?: JSONArray()
            val models = (0 until list.length()).mapNotNull { i ->
                list.optJSONObject(i)?.let { it.optString("id").ifBlank { it.optString("name") } }?.takeIf { it.isNotBlank() }
            }.sortedBy { it.lowercase() }
            ProviderResult(true, "Connected to ${p.name}. ${models.size} models available.", models)
        }
    }

    fun ask(question: String): ProviderResult = chat(SPOKEN_ANSWER_PROMPT, question, 300)

    /** One system + user exchange with the configured provider. */
    fun chat(system: String, user: String, maxTokens: Int): ProviderResult {
        val (ok, why) = isConfigured()
        if (!ok) return ProviderResult(false, why)
        val s = settings()
        val p = find(s.providerId)!!
        val base = (endpoint(p, s) as EndpointPolicy.Result.Ok).base
        val key = readKey(p.id)!!
        val tokens = if (p.id == "sarvam") maxOf(maxTokens, 1024) else maxTokens // Sarvam counts reasoning tokens in max_tokens
        return guarded(p) {
            val res = http.send(chatRequest(p, base, key, s.model!!, system, user, tokens))
            if (!res.ok) return@guarded ProviderResult(false, explain(res, p))
            val body = JSONObject(res.text())
            val text = if (p.protocol == ReasoningProtocol.Anthropic) {
                body.optJSONArray("content")?.optJSONObject(0)?.optString("text")
            } else {
                body.optJSONArray("choices")?.optJSONObject(0)?.optJSONObject("message")?.optString("content")
            }
            if (text.isNullOrBlank()) ProviderResult(false, "${p.name} sent an empty answer.") else ProviderResult(true, text.trim())
        }
    }

    internal fun chatRequest(p: ProviderInfo, base: String, key: String, model: String, system: String?, user: String, maxTokens: Int): HttpRequest {
        val body = if (p.protocol == ReasoningProtocol.Anthropic) {
            JSONObject().put("model", model).put("max_tokens", maxTokens).apply { system?.let { put("system", it) } }
                .put("messages", JSONArray().put(JSONObject().put("role", "user").put("content", user)))
        } else {
            val messages = JSONArray()
            system?.let { messages.put(JSONObject().put("role", "system").put("content", it)) }
            messages.put(JSONObject().put("role", "user").put("content", user))
            JSONObject().put("model", model).put("max_tokens", maxTokens).put("messages", messages)
        }
        val path = if (p.protocol == ReasoningProtocol.Anthropic) "messages" else "chat/completions"
        return HttpRequest("POST", EndpointPolicy.join(base, path), headers(p, key), body.toString().toByteArray(Charsets.UTF_8), "application/json")
    }

    private fun headers(p: ProviderInfo, key: String): Map<String, String> = when {
        p.protocol == ReasoningProtocol.Anthropic -> mapOf("x-api-key" to key, "anthropic-version" to "2023-06-01")
        p.id == "sarvam" -> mapOf("Authorization" to "Bearer $key", "api-subscription-key" to key)
        else -> mapOf("Authorization" to "Bearer $key")
    }

    private fun endpoint(p: ProviderInfo, s: ReasoningSettings) =
        EndpointPolicy.resolve(
            when (p.id) {
                "custom" -> s.customBaseUrl
                "freellmapi" -> s.freeUrl
                else -> p.baseUrl
            },
            s.allowCloud,
        )

    private inline fun guarded(p: ProviderInfo, block: () -> ProviderResult): ProviderResult = try {
        block()
    } catch (e: IOException) {
        ProviderResult(false, "Couldn't reach ${p.name}: ${e.message}")
    } catch (e: org.json.JSONException) {
        ProviderResult(false, "${p.name} sent an answer Relay couldn't read.")
    }

    private fun explain(res: HttpResponse, p: ProviderInfo): String = when (res.status) {
        401, 403 -> "${p.name} rejected the key. Check it in API setup."
        402 -> "${p.name} says the account has no credits."
        404 -> "${p.name} doesn't recognise that model or address."
        429 -> "${p.name} says you're over your limit right now."
        in 500..599 -> "${p.name} is having problems right now."
        else -> "${p.name} answered with error ${res.status}."
    }
}
