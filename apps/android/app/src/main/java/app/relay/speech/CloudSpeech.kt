package app.relay.speech

import android.util.Base64
import app.relay.data.SpeechSettings
import app.relay.net.EndpointPolicy
import app.relay.net.HttpRequest
import app.relay.net.HttpResponse
import app.relay.net.HttpTransport
import app.relay.net.Multipart
import org.json.JSONException
import org.json.JSONObject
import java.io.IOException

enum class SpeechKind { Stt, Tts }

enum class SpeechProtocol { Device, OpenAi, Sarvam }

data class SpeechProviderInfo(
    val id: String,
    val name: String,
    val protocol: SpeechProtocol,
    val baseUrl: String,
    val keyId: String,
    val sttModel: String,
    val ttsModel: String,
    val voice: String,
    val maxTtsChars: Int,
)

data class SpeechResult(val ok: Boolean, val message: String, val text: String? = null, val audio: List<ByteArray>? = null)

/**
 * Cloud speech through documented REST APIs, used only when the user picks a cloud provider and
 * allows cloud (ADR-0009). The phone's own recognizer and voice stay the default and the fallback.
 * OpenAI-compatible: POST /audio/transcriptions (multipart) and /audio/speech (WAV back).
 * Sarvam: POST /speech-to-text (multipart, api-subscription-key) and /text-to-speech (base64 WAV).
 */
class CloudSpeech(
    private val http: HttpTransport,
    private val settings: () -> SpeechSettings,
    private val allowCloud: () -> Boolean,
    private val readKey: (String) -> String?,
    private val base64: (String) -> ByteArray = { Base64.decode(it, Base64.DEFAULT) },
    /** FreeLLMAPI's address, shared with reasoning (its key is bound to that one address). */
    private val freeUrl: () -> String? = { null },
) {
    companion object {
        val Catalog = listOf(
            SpeechProviderInfo("android", "This phone", SpeechProtocol.Device, "", "", "", "", "", Int.MAX_VALUE),
            SpeechProviderInfo("openai", "OpenAI", SpeechProtocol.OpenAi, "https://api.openai.com/v1", "openai", "gpt-transcribe", "gpt-4o-mini-tts", "alloy", 4096),
            SpeechProviderInfo("sarvam", "Sarvam AI", SpeechProtocol.Sarvam, "https://api.sarvam.ai", "sarvam", "saaras:v4", "bulbul:v3", "shubh", 2500),
            SpeechProviderInfo("freellmapi", "FreeLLMAPI", SpeechProtocol.OpenAi, "", "freellmapi", "auto", "auto", "alloy", 4096),
            // Its own key, never the custom reasoning key: the speech address is typed separately.
            SpeechProviderInfo("custom", "Custom OpenAI-compatible", SpeechProtocol.OpenAi, "", "custom-speech", "whisper-1", "tts-1", "alloy", 4096),
        )

        fun find(id: String?) = Catalog.firstOrNull { it.id == id }

        /** Split text into pieces no longer than [max], preferring sentence ends. */
        fun chunk(text: String, max: Int): List<String> {
            var rest = text.trim()
            val out = mutableListOf<String>()
            while (rest.length > max) {
                var cut = rest.lastIndexOfAny(charArrayOf('.', '!', '?', '\n'), max - 1)
                if (cut < max / 2) cut = rest.lastIndexOf(' ', max - 1)
                if (cut <= 0) cut = max - 1
                out += rest.substring(0, cut + 1).trim()
                rest = rest.substring(cut + 1).trim()
            }
            if (rest.isNotEmpty()) out += rest
            return out
        }
    }

    fun provider(kind: SpeechKind): SpeechProviderInfo? = find(if (kind == SpeechKind.Stt) settings().sttProvider else settings().ttsProvider)

    fun isCloud(kind: SpeechKind) = provider(kind)?.protocol.let { it != null && it != SpeechProtocol.Device }

    fun isReady(kind: SpeechKind): Pair<Boolean, String> {
        val p = provider(kind) ?: return false to "That speech provider isn't known."
        if (p.protocol == SpeechProtocol.Device) return true to ""
        if (readKey(p.keyId) == null) return false to "Add your ${p.name} key in API setup."
        return when (val e = endpoint(p)) {
            is EndpointPolicy.Result.Refused -> false to e.reason
            is EndpointPolicy.Result.Ok -> true to ""
        }
    }

    /** One utterance (WAV) to text. */
    fun transcribe(wav: ByteArray): SpeechResult {
        val p = provider(SpeechKind.Stt)
        if (p == null || p.protocol == SpeechProtocol.Device) return SpeechResult(false, "Speech to text is set to this phone.")
        val (ready, why) = isReady(SpeechKind.Stt)
        if (!ready) return SpeechResult(false, why)
        val base = (endpoint(p) as EndpointPolicy.Result.Ok).base
        val key = readKey(p.keyId)!!
        val s = settings()
        val model = s.sttModel?.takeIf { it.isNotBlank() } ?: p.sttModel
        val language = s.sttLanguage?.trim()?.takeIf { it.isNotEmpty() }
        val form = Multipart().file("file", "utterance.wav", "audio/wav", wav).field("model", model)
        val path = if (p.protocol == SpeechProtocol.Sarvam) {
            form.field("mode", "transcribe").field("language_code", language ?: "unknown")
            "speech-to-text"
        } else {
            form.field("response_format", "json")
            language?.let { form.field("language", it.substringBefore('-').lowercase()) } // ISO-639-1
            "audio/transcriptions"
        }
        val (body, type) = form.build()
        return guarded(p) {
            val res = http.send(HttpRequest("POST", EndpointPolicy.join(base, path), auth(p, key), body, type))
            if (!res.ok) return@guarded SpeechResult(false, explain(res, p))
            val json = JSONObject(res.text())
            val text = (if (p.protocol == SpeechProtocol.Sarvam) json.optString("transcript") else json.optString("text")).trim()
            SpeechResult(true, if (text.isEmpty()) "Nothing was heard." else "Transcribed.", text)
        }
    }

    /** Text to one or more WAV clips (long text is split at sentence ends). */
    fun synthesize(text: String): SpeechResult {
        val p = provider(SpeechKind.Tts)
        if (p == null || p.protocol == SpeechProtocol.Device) return SpeechResult(false, "The voice is set to this phone.")
        val (ready, why) = isReady(SpeechKind.Tts)
        if (!ready) return SpeechResult(false, why)
        val base = (endpoint(p) as EndpointPolicy.Result.Ok).base
        val key = readKey(p.keyId)!!
        val s = settings()
        val clips = mutableListOf<ByteArray>()
        for (part in chunk(text, p.maxTtsChars)) {
            val request = if (p.protocol == SpeechProtocol.Sarvam) {
                val body = JSONObject().put("text", part)
                    .put("language_code", s.ttsLanguage?.takeIf { it.isNotBlank() } ?: "en-IN")
                    .put("model", s.ttsModel?.takeIf { it.isNotBlank() } ?: p.ttsModel)
                    .put("speaker", s.ttsVoice?.takeIf { it.isNotBlank() } ?: p.voice)
                    .put("output_audio_codec", "wav")
                HttpRequest("POST", EndpointPolicy.join(base, "text-to-speech"), auth(p, key), body.toString().toByteArray(), "application/json")
            } else {
                val body = JSONObject().put("model", s.ttsModel?.takeIf { it.isNotBlank() } ?: p.ttsModel).put("input", part)
                    .put("voice", s.ttsVoice?.takeIf { it.isNotBlank() } ?: p.voice).put("response_format", "wav")
                HttpRequest("POST", EndpointPolicy.join(base, "audio/speech"), auth(p, key), body.toString().toByteArray(), "application/json")
            }
            val r = guarded(p) {
                val res = http.send(request)
                if (!res.ok) return@guarded SpeechResult(false, explain(res, p))
                if (p.protocol == SpeechProtocol.Sarvam) {
                    val audios = JSONObject(res.text()).optJSONArray("audios")
                    if (audios != null) for (i in 0 until audios.length()) audios.optString(i).takeIf { it.isNotEmpty() }?.let { clips += base64(it) }
                } else {
                    clips += res.body
                }
                SpeechResult(true, "ok")
            }
            if (!r.ok) return r
        }
        return if (clips.isNotEmpty() && clips.all { Wav.parse(it) != null }) SpeechResult(true, "${p.name} voice ready.", audio = clips)
        else SpeechResult(false, "${p.name} sent audio Relay can't play.")
    }

    private fun endpoint(p: SpeechProviderInfo) = EndpointPolicy.resolve(
        when (p.id) {
            "custom" -> settings().customBaseUrl
            "freellmapi" -> freeUrl()
            else -> p.baseUrl
        },
        allowCloud(),
    )

    private fun auth(p: SpeechProviderInfo, key: String) =
        if (p.protocol == SpeechProtocol.Sarvam) mapOf("api-subscription-key" to key) else mapOf("Authorization" to "Bearer $key")

    private inline fun guarded(p: SpeechProviderInfo, block: () -> SpeechResult): SpeechResult = try {
        block()
    } catch (e: IOException) {
        SpeechResult(false, "Couldn't reach ${p.name}: ${e.message}")
    } catch (e: JSONException) {
        SpeechResult(false, "${p.name} sent an answer Relay couldn't read.")
    } catch (e: IllegalArgumentException) {
        SpeechResult(false, "${p.name} sent an answer Relay couldn't read.")
    }

    private fun explain(res: HttpResponse, p: SpeechProviderInfo): String {
        val head = when (res.status) {
            401, 403 -> "${p.name} rejected the key. Check it in API setup."
            402 -> "${p.name} says the account has no credits."
            404 -> "${p.name} doesn't recognise that model or address."
            429 -> "${p.name} says you're over your limit right now."
            in 500..599 -> "${p.name} is having problems right now."
            else -> "${p.name} answered with error ${res.status}."
        }
        val detail = runCatching { JSONObject(res.text()).optJSONObject("error")?.optString("message") }.getOrNull()
            ?.takeIf { it.isNotBlank() }?.let { if (it.length > 160) it.take(160) + "…" else it }
        return if (detail == null) head else "$head ($detail)"
    }
}
