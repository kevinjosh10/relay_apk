package app.relay.data

import android.content.Context

/** The user's reasoning choice. Keys live in [Secrets], never here. */
data class ReasoningSettings(
    val providerId: String? = null,
    val model: String? = null,
    val customBaseUrl: String? = null,
    /** FreeLLMAPI (self-hosted, free models) address, e.g. http://192.168.1.20:31415/v1. Used for its reasoning and speech. */
    val freeUrl: String? = null,
    /** Off by default (ADR-0002): with it off, nothing leaves the phone. Also gates cloud speech. */
    val allowCloud: Boolean = false,
)

/** The user's speech choices ("android" = the phone's own recognizer and voice). */
data class SpeechSettings(
    val sttProvider: String = "android",
    val sttModel: String? = null,
    val sttLanguage: String? = null,
    val ttsProvider: String = "android",
    val ttsModel: String? = null,
    val ttsVoice: String? = null,
    val ttsLanguage: String? = null,
    val customBaseUrl: String? = null,
)

/**
 * How Relay talks and looks (Addendum E). Switching mode never touches conversations, History,
 * keys or provider settings — they live elsewhere.
 */
data class Experience(
    /** "normal" or "accessibility"; null until chosen in onboarding. */
    val mode: String? = null,
    /** essential | balanced | detailed | complete */
    val narration: String = "balanced",
    /** Speech speed, 0.5–2.0. */
    val rate: Float = 1.0f,
    /** off | light | strong */
    val haptics: String = "light",
    /** BCP-47, e.g. en-IN; null = the phone's language. */
    val language: String? = null,
    /** 1.0–2.0, multiplies the system font size in Relay's own screens. */
    val textScale: Float = 1.0f,
    /** Speak only to headphones or the earpiece, never the loudspeaker. */
    val privateAudio: Boolean = false,
    /** Play Relay's voice on the accessibility stream so TalkBack's volume and ducking apply. */
    val screenReaderStream: Boolean = true,
) {
    val accessibility get() = mode == "accessibility"
}

class SettingsStore(context: Context) {
    private val prefs = context.getSharedPreferences("relay.settings", Context.MODE_PRIVATE)

    var reasoning: ReasoningSettings
        get() = ReasoningSettings(
            prefs.getString("r.provider", null), prefs.getString("r.model", null),
            prefs.getString("r.url", null), prefs.getString("r.freeUrl", null), prefs.getBoolean("r.cloud", false),
        )
        set(v) {
            prefs.edit().putString("r.provider", v.providerId).putString("r.model", v.model)
                .putString("r.url", v.customBaseUrl).putString("r.freeUrl", v.freeUrl).putBoolean("r.cloud", v.allowCloud).apply()
        }

    var speech: SpeechSettings
        get() = SpeechSettings(
            prefs.getString("s.stt", null) ?: "android", prefs.getString("s.sttModel", null), prefs.getString("s.sttLang", null),
            prefs.getString("s.tts", null) ?: "android", prefs.getString("s.ttsModel", null), prefs.getString("s.ttsVoice", null),
            prefs.getString("s.ttsLang", null), prefs.getString("s.url", null),
        )
        set(v) {
            prefs.edit().putString("s.stt", v.sttProvider).putString("s.sttModel", v.sttModel).putString("s.sttLang", v.sttLanguage)
                .putString("s.tts", v.ttsProvider).putString("s.ttsModel", v.ttsModel).putString("s.ttsVoice", v.ttsVoice)
                .putString("s.ttsLang", v.ttsLanguage).putString("s.url", v.customBaseUrl).apply()
        }

    /** Show the edge light while Relay is on (owner default: on). */
    var edgeLight: Boolean
        get() = prefs.getBoolean("ui.edge", true)
        set(v) = prefs.edit().putBoolean("ui.edge", v).apply()

    /** The user allowed sending screen contents (never password fields) to the reasoning provider. */
    var shareScreen: Boolean
        get() = prefs.getBoolean("agent.screen", false)
        set(v) = prefs.edit().putBoolean("agent.screen", v).apply()

    var experience: Experience
        get() = Experience(
            prefs.getString("x.mode", null), prefs.getString("x.narration", "balanced")!!, prefs.getFloat("x.rate", 1f),
            prefs.getString("x.haptics", "light")!!, prefs.getString("x.lang", null), prefs.getFloat("x.textScale", 1f),
            prefs.getBoolean("x.private", false), prefs.getBoolean("x.srStream", true),
        )
        set(v) {
            prefs.edit().putString("x.mode", v.mode).putString("x.narration", v.narration).putFloat("x.rate", v.rate.coerceIn(0.5f, 2f))
                .putString("x.haptics", v.haptics).putString("x.lang", v.language).putFloat("x.textScale", v.textScale.coerceIn(1f, 2f))
                .putBoolean("x.private", v.privateAudio).putBoolean("x.srStream", v.screenReaderStream).apply()
        }

    /** Pure black ground and white text (tokens HighContrast). */
    var highContrast: Boolean
        get() = prefs.getBoolean("ui.hc", false)
        set(v) = prefs.edit().putBoolean("ui.hc", v).apply()
}
