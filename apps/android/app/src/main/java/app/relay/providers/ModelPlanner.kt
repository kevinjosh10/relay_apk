package app.relay.providers

import app.relay.core.Autonomy
import app.relay.core.DecideResult
import app.relay.core.PlanResult
import app.relay.core.RelayCore
import org.json.JSONArray
import org.json.JSONException
import org.json.JSONObject
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/** A plan that came from a reasoning model (validated and authorized locally) plus its spoken reply. */
data class ModelPlan(val plan: PlanResult, val reply: String, val rejected: List<String>, val kind: String)

data class PlannerOutcome(val plan: ModelPlan?, val error: String?)

/**
 * Turns any request the offline parser couldn't map into Relay actions with the configured
 * reasoning provider. The model only PROPOSES actions in Relay's typed schema; relay-core
 * validates every field and applies policy before anything runs. Only the request, launchable app
 * names and the local time are sent — never screen content, notifications or keys.
 */
class ModelPlanner(private val reasoning: ReasoningService, private val core: RelayCore, private val appNames: () -> List<String>) {

    fun plan(utterance: String, autonomy: Autonomy): PlannerOutcome {
        val (ok, why) = reasoning.isConfigured()
        if (!ok) return PlannerOutcome(null, why)
        val time = SimpleDateFormat("EEEE d MMMM yyyy, HH:mm", Locale.getDefault()).format(Date())
        val user = "Installed apps: ${appNames().take(400).joinToString(", ")}\nLocal time: $time\nRequest: $utterance"
        val r = reasoning.chat(SYSTEM, user, 700)
        if (!r.ok) return PlannerOutcome(null, r.message)
        val reply = extractJson(r.message) ?: return PlannerOutcome(null, "The reasoning model didn't reply in the expected format.")
        val type = reply.optString("type", "actions")
        val text = reply.optString("reply", "").trim()
        val proposed = reply.optJSONArray("actions") ?: JSONArray()
        val decided: DecideResult = core.decide(proposed, isFinal = true, autonomy)
        val plan = PlanResult(utterance, decided.steps, emptyList(), decided.needsConfirmation)
        return PlannerOutcome(ModelPlan(plan, if (type == "actions") "" else text, decided.rejected, type), null)
    }

    companion object {
        /** Models sometimes wrap JSON in code fences or add a sentence; take the outermost object. */
        fun extractJson(text: String): JSONObject? {
            val start = text.indexOf('{')
            val end = text.lastIndexOf('}')
            if (start < 0 || end <= start) return null
            return try {
                JSONObject(text.substring(start, end + 1))
            } catch (e: JSONException) {
                null
            }
        }

        const val SYSTEM = """You turn a person's spoken request into actions for Relay, a voice assistant on their Android phone.
Reply with ONE JSON object and nothing else:
{"type": "actions" | "answer" | "unsupported", "actions": [ ... ], "reply": "..."}

type "actions": the request can be done with the actions below. "reply" is empty.
type "answer": the request is a question; "actions" is []; "reply" answers in at most two short spoken sentences, plain text.
type "unsupported": it needs something not in the list; "actions" is []; "reply" says in one short sentence what you can't do yet.

Allowed actions (use these exact shapes):
{"kind":"open_app","app":"<exact name from the installed apps list>"}
{"kind":"switch_to","app":"<app name>"}
{"kind":"close_app","app":"<app name>"}   (on a phone this leaves the app and goes to the home screen)
{"kind":"close_active_window"}            (goes back one screen)
{"kind":"open_url","url":"https://...","label":"<short name to say>"}
{"kind":"web_search","query":"...","site":"Google","url":"https://www.google.com/search?q=<url-encoded query>"}
  other search urls: YouTube https://www.youtube.com/results?search_query=..., Wikipedia https://en.wikipedia.org/w/index.php?search=...,
  Google Maps https://www.google.com/maps/search/..., Amazon https://www.amazon.in/s?k=..., GitHub https://github.com/search?q=...
{"kind":"type_text","text":"..."}   (types into the text field that has focus; never sends or submits)
{"kind":"volume","change":"up"|"down"|"mute"|"unmute"}
{"kind":"media","command":"play_pause"|"next"|"previous"}
{"kind":"tell_time"}
{"kind":"tell_date"}

Rules: use only app names from the installed list; never invent apps; only https web addresses;
to type into an app, open it first, then type_text; keep the user's words exact when typing;
several actions run in order. Do not add explanations outside the JSON."""
    }
}
