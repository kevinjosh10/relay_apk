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
        else -> RelayAction.Unknown(kind)
    }

    fun decision(o: JSONObject): Decision = when (o.getString("decision")) {
        "allow" -> Decision.Allow
        "confirm" -> Decision.Confirm(o.getString("prompt"))
        else -> Decision.Deny(o.optString("reason", "Not allowed."))
    }

    fun strings(array: JSONArray?): List<String> = if (array == null) emptyList() else (0 until array.length()).map { array.getString(it) }
}
