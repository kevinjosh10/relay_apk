package app.relay

import app.relay.core.Decision
import app.relay.core.RelayAction
import app.relay.core.RelayCore
import app.relay.core.RelayCoreException
import app.relay.data.ReasoningSettings
import app.relay.data.SpeechSettings
import app.relay.net.HttpRequest
import app.relay.net.HttpResponse
import app.relay.net.HttpTransport
import app.relay.providers.ReasoningService
import app.relay.speech.CloudSpeech
import app.relay.speech.SpeechKind
import app.relay.speech.Wav
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * Request/response contracts of the Android provider adapters, checked against the documented APIs
 * (same shapes as the Windows contract tests). The transport only records the request and returns
 * a documented response; live behaviour is verified separately with real keys.
 */
class ProviderContractTest {
    private class Recorder(var status: Int = 200, var reply: ByteArray = "{}".toByteArray()) : HttpTransport {
        val requests = mutableListOf<HttpRequest>()
        override fun send(request: HttpRequest): HttpResponse {
            requests += request
            return HttpResponse(status, reply)
        }
    }

    private val wav = Wav.fromPcm16(ByteArray(3200), 16000)
    private fun speech(t: Recorder, s: SpeechSettings, cloud: Boolean = true) =
        CloudSpeech(t, { s }, { cloud }, { "test-key-$it" }, base64 = { java.util.Base64.getDecoder().decode(it) })

    @Test fun sarvam_transcription_is_the_documented_multipart_request() {
        val t = Recorder(reply = """{"transcript":" open the calculator ","language_code":"en-IN"}""".toByteArray())
        val r = speech(t, SpeechSettings(sttProvider = "sarvam")).transcribe(wav)
        assertTrue(r.message, r.ok)
        assertEquals("open the calculator", r.text)
        val req = t.requests.single()
        assertEquals("https://api.sarvam.ai/speech-to-text", req.url)
        assertEquals("test-key-sarvam", req.headers["api-subscription-key"])
        assertFalse(req.headers.containsKey("Authorization"))
        val body = String(req.body!!, Charsets.ISO_8859_1)
        assertTrue(req.contentType!!.startsWith("multipart/form-data; boundary="))
        listOf("name=\"model\"\r\n\r\nsaaras:v4", "name=\"mode\"\r\n\r\ntranscribe", "name=\"language_code\"\r\n\r\nunknown", "filename=\"utterance.wav\"")
            .forEach { assertTrue(it, body.contains(it)) }
    }

    @Test fun openai_transcription_uses_bearer_and_iso_language() {
        val t = Recorder(reply = """{"text":"what time is it"}""".toByteArray())
        val r = speech(t, SpeechSettings(sttProvider = "openai", sttModel = "whisper-1", sttLanguage = "en-IN")).transcribe(wav)
        assertEquals("what time is it", r.text)
        val req = t.requests.single()
        assertEquals("https://api.openai.com/v1/audio/transcriptions", req.url)
        assertEquals("Bearer test-key-openai", req.headers["Authorization"])
        assertTrue(String(req.body!!, Charsets.ISO_8859_1).contains("name=\"language\"\r\n\r\nen\r\n"))
    }

    @Test fun sarvam_voice_decodes_base64_wav() {
        val t = Recorder(reply = JSONObject().put("audios", JSONArray().put(java.util.Base64.getEncoder().encodeToString(wav))).toString().toByteArray())
        val r = speech(t, SpeechSettings(ttsProvider = "sarvam", ttsVoice = "priya")).synthesize("Done.")
        assertTrue(r.message, r.ok)
        assertEquals(wav.toList(), r.audio!!.single().toList())
        val body = JSONObject(String(t.requests.single().body!!))
        assertEquals("en-IN", body.getString("language_code"))
        assertEquals("bulbul:v3", body.getString("model"))
        assertEquals("priya", body.getString("speaker"))
        assertEquals("wav", body.getString("output_audio_codec"))
    }

    @Test fun custom_speech_uses_its_own_key_never_the_reasoning_gateway_key() {
        val t = Recorder(reply = "{\"text\":\"hi\"}".toByteArray())
        speech(t, SpeechSettings(sttProvider = "custom", customBaseUrl = "https://speech.example.net/v1")).transcribe(wav)
        val req = t.requests.single()
        assertEquals("https://speech.example.net/v1/audio/transcriptions", req.url)
        assertEquals("Bearer test-key-custom-speech", req.headers["Authorization"])
    }

    @Test fun nothing_leaves_the_phone_while_cloud_is_off() {
        val t = Recorder()
        val s = speech(t, SpeechSettings(sttProvider = "sarvam", ttsProvider = "openai"), cloud = false)
        assertFalse(s.isReady(SpeechKind.Stt).first)
        assertFalse(s.transcribe(wav).ok)
        assertFalse(s.synthesize("hi").ok)
        assertTrue(t.requests.isEmpty())
    }

    @Test fun rejected_key_is_explained_without_echoing_it() {
        val t = Recorder(403, """{"error":{"message":"Invalid API key","code":"invalid_api_key_error"}}""".toByteArray())
        val r = speech(t, SpeechSettings(sttProvider = "sarvam")).transcribe(wav)
        assertFalse(r.ok)
        assertTrue(r.message.contains("rejected the key") && r.message.contains("Invalid API key"))
        assertFalse(r.message.contains("test-key"))
    }

    @Test fun sarvam_chat_sends_both_documented_auth_headers_and_room_for_reasoning() {
        val t = Recorder(reply = """{"choices":[{"message":{"content":"Hello."}}]}""".toByteArray())
        val svc = ReasoningService(t, { ReasoningSettings("sarvam", "sarvam-105b", null, allowCloud = true) }, { "k" })
        val r = svc.ask("hi")
        assertTrue(r.message, r.ok)
        assertEquals("Hello.", r.message)
        val req = t.requests.single()
        assertEquals("https://api.sarvam.ai/v2/chat/completions", req.url)
        assertEquals("k", req.headers["api-subscription-key"])
        assertEquals("Bearer k", req.headers["Authorization"])
        assertEquals(1024, JSONObject(String(req.body!!)).getInt("max_tokens"))
    }

    @Test fun sarvam_connection_test_is_a_real_one_token_chat() {
        val t = Recorder(reply = """{"choices":[{"message":{"content":"ok"}}]}""".toByteArray())
        val svc = ReasoningService(t, { ReasoningSettings(allowCloud = true) }, { "k" })
        val r = svc.test("sarvam", null)
        assertTrue(r.ok)
        assertEquals("sarvam-105b", r.models.first())
        assertEquals(16, JSONObject(String(t.requests.single().body!!)).getInt("max_tokens"))
    }

    @Test fun core_json_maps_to_typed_plans_and_errors() {
        val core = RelayCore { req ->
            val op = JSONObject(req).getString("op")
            if (op == "plan") """{"ok":true,"result":{"utterance":"open notes","steps":[{"action":{"kind":"open_app","app":"Notes"},"describe":"Open Notes","risk":"safe","decision":{"decision":"allow"}},{"action":{"kind":"close_app","app":"Notes"},"describe":"Close Notes","risk":"consequential","decision":{"decision":"confirm","prompt":"Close Notes?"}}],"unresolved":[],"needs_confirmation":true}}"""
            else """{"ok":false,"error":{"code":"bad_request","message":"nope"}}"""
        }
        val plan = core.plan("open notes", true, app.relay.core.Autonomy.Assist)
        assertEquals(RelayAction.OpenApp("Notes"), plan.steps[0].action)
        assertEquals(Decision.Allow, plan.steps[0].decision)
        assertEquals(Decision.Confirm("Close Notes?"), plan.steps[1].decision)
        try {
            core.decide(JSONArray(), true, app.relay.core.Autonomy.Assist)
            throw AssertionError("expected an error")
        } catch (e: RelayCoreException) {
            assertEquals("bad_request", e.code)
        }
    }
}
