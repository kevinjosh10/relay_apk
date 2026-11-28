package app.relay.data

import android.content.Context

/** The user's reasoning choice. Keys live in [Secrets], never here. */
data class ReasoningSettings(
    val providerId: String? = null,
    val model: String? = null,
    val customBaseUrl: String? = null,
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

class SettingsStore(context: Context) {
    private val prefs = context.getSharedPreferences("relay.settings", Context.MODE_PRIVATE)

    var reasoning: ReasoningSettings
        get() = ReasoningSettings(
            prefs.getString("r.provider", null), prefs.getString("r.model", null),
            prefs.getString("r.url", null), prefs.getBoolean("r.cloud", false),
        )
        set(v) {
            prefs.edit().putString("r.provider", v.providerId).putString("r.model", v.model)
                .putString("r.url", v.customBaseUrl).putBoolean("r.cloud", v.allowCloud).apply()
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

    /** Pure black ground and white text (tokens HighContrast). */
    var highContrast: Boolean
        get() = prefs.getBoolean("ui.hc", false)
        set(v) = prefs.edit().putBoolean("ui.hc", v).apply()
}
