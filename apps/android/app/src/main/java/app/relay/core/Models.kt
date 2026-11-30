package app.relay.core

import org.json.JSONArray
import org.json.JSONObject

// Kotlin mirrors of relay-core's JSON (core/intent/src/model.rs, core/execution-policy, core/voice).

sealed interface RelayAction {
    data class OpenApp(val app: String) : RelayAction
    data class OpenUrl(val url: String, val label: String) : RelayAction
    data class WebSearch(val query: String, val site: String, val url: String) : RelayAction
    data class SwitchTo(val app: String) : RelayAction
    data class CloseApp(val app: String) : RelayAction
    data object CloseActiveWindow : RelayAction
    data class TypeText(val text: String) : RelayAction
    data class Volume(val change: String) : RelayAction
    data class Media(val command: String) : RelayAction
    data object TellTime : RelayAction
    data object TellDate : RelayAction
    data class Ask(val question: String) : RelayAction
    data object Stop : RelayAction
    data object StopListening : RelayAction
    // Acting on what is on screen. label/role always come from the screen snapshot, never a model.
    data class Tap(val target: Int, val label: String, val role: String) : RelayAction
    data class LongPress(val target: Int, val label: String, val role: String) : RelayAction
    data class SetText(val target: Int, val label: String, val role: String, val text: String) : RelayAction
    data class Scroll(val direction: String, val target: Int?) : RelayAction
    data class TapLabel(val label: String) : RelayAction
    data object Back : RelayAction
    data object Home : RelayAction
    data class PressKey(val key: String) : RelayAction
    data object DescribeScreen : RelayAction
    /** Opens a draft (sms or email) with the text written; sending is a separate, confirmed press. */
    data class ComposeMessage(val channel: String, val to: String, val text: String) : RelayAction
    /** A kind this app version doesn't know; never executed. */
    data class Unknown(val kind: String) : RelayAction
}

sealed interface Decision {
    data object Allow : Decision
    data class Confirm(val prompt: String) : Decision
    data class Deny(val reason: String) : Decision
}

data class PlannedStep(val action: RelayAction, val describe: String, val risk: String, val decision: Decision)

data class PlanResult(val utterance: String, val steps: List<PlannedStep>, val unresolved: List<String>, val needsConfirmation: Boolean)

data class DecideResult(val steps: List<PlannedStep>, val rejected: List<String>, val needsConfirmation: Boolean)

data class NameMatch(val candidate: String, val score: Float)

data class VoiceSession(val state: String, val alwaysOn: Boolean) {
    fun toJson(): JSONObject = JSONObject().put("state", state).put("always_on", alwaysOn)

    companion object {
        val Idle = VoiceSession("idle", false)
    }
}

internal object Models {
    fun steps(array: JSONArray): List<PlannedStep> = (0 until array.length()).map { i ->
        val s = array.getJSONObject(i)
        PlannedStep(action(s.getJSONObject("action")), s.getString("describe"), s.getString("risk"), decision(s.getJSONObject("decision")))
    }

    fun action(o: JSONObject): RelayAction = when (val kind = o.getString("kind")) {
        "open_app" -> RelayAction.OpenApp(o.getString("app"))
        "open_url" -> RelayAction.OpenUrl(o.getString("url"), o.getString("label"))
        "web_search" -> RelayAction.WebSearch(o.getString("query"), o.getString("site"), o.getString("url"))
        "switch_to" -> RelayAction.SwitchTo(o.getString("app"))
        "close_app" -> RelayAction.CloseApp(o.getString("app"))
        "close_active_window" -> RelayAction.CloseActiveWindow
        "type_text" -> RelayAction.TypeText(o.getString("text"))
        "volume" -> RelayAction.Volume(o.getString("change"))
        "media" -> RelayAction.Media(o.getString("command"))
        "tell_time" -> RelayAction.TellTime
        "tell_date" -> RelayAction.TellDate
        "ask" -> RelayAction.Ask(o.getString("question"))
        "stop" -> RelayAction.Stop
        "stop_listening" -> RelayAction.StopListening
        "tap" -> RelayAction.Tap(o.optInt("target", 0), o.optString("label", ""), o.optString("role", ""))
        "long_press" -> RelayAction.LongPress(o.optInt("target", 0), o.optString("label", ""), o.optString("role", ""))
        "set_text" -> RelayAction.SetText(o.optInt("target", 0), o.optString("label", ""), o.optString("role", ""), o.optString("text", ""))
        "scroll" -> RelayAction.Scroll(o.optString("direction", "down"), if (o.isNull("target") || !o.has("target")) null else o.optInt("target"))
        "tap_label" -> RelayAction.TapLabel(o.optString("label", ""))
        "back" -> RelayAction.Back
        "home" -> RelayAction.Home
        "press_key" -> RelayAction.PressKey(o.optString("key", "enter"))
        "describe_screen" -> RelayAction.DescribeScreen
        "compose_message" -> RelayAction.ComposeMessage(o.optString("channel", "sms"), o.optString("to", ""), o.optString("text", ""))
        else -> RelayAction.Unknown(kind)
    }

    /** The UI actions the platform builds (from a model proposal plus the real screen) back to relay-core JSON. */
    fun toJson(a: RelayAction): JSONObject = when (a) {
        is RelayAction.Tap -> JSONObject().put("kind", "tap").put("target", a.target).put("label", a.label).put("role", a.role)
        is RelayAction.LongPress -> JSONObject().put("kind", "long_press").put("target", a.target).put("label", a.label).put("role", a.role)
        is RelayAction.SetText -> JSONObject().put("kind", "set_text").put("target", a.target).put("label", a.label).put("role", a.role).put("text", a.text)
        is RelayAction.Scroll -> JSONObject().put("kind", "scroll").put("direction", a.direction).put("target", a.target ?: JSONObject.NULL)
        is RelayAction.TapLabel -> JSONObject().put("kind", "tap_label").put("label", a.label)
        RelayAction.Back -> JSONObject().put("kind", "back")
        RelayAction.Home -> JSONObject().put("kind", "home")
        is RelayAction.PressKey -> JSONObject().put("kind", "press_key").put("key", a.key)
        RelayAction.DescribeScreen -> JSONObject().put("kind", "describe_screen")
        else -> throw IllegalArgumentException("not a UI action: $a")
    }

    fun decision(o: JSONObject): Decision = when (o.getString("decision")) {
        "allow" -> Decision.Allow
        "confirm" -> Decision.Confirm(o.getString("prompt"))
        else -> Decision.Deny(o.optString("reason", "Not allowed."))
    }

    fun strings(array: JSONArray?): List<String> = if (array == null) emptyList() else (0 until array.length()).map { array.getString(it) }
}
