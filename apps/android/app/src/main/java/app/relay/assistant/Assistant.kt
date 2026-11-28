package app.relay.assistant

import app.relay.core.Autonomy
import app.relay.core.Decision
import app.relay.core.PlanResult
import app.relay.core.RelayAction
import app.relay.core.RelayCore
import app.relay.core.RelayCoreException
import app.relay.core.VoiceSession
import app.relay.data.History
import app.relay.data.Outcome
import app.relay.exec.ActionResult
import app.relay.exec.Executor
import app.relay.providers.PlannerOutcome
import org.json.JSONObject

data class StepReport(val description: String, val outcome: Outcome, val spoken: String, val detail: String)

/** Ask a question aloud and return the reply (null on timeout). */
typealias Ask = suspend (String) -> String?

/**
 * The conversation loop for one utterance — the same flow as the Windows engine: plan in
 * relay-core, hand unmatched requests to the model planner (proposals only), read back when the
 * recognizer was unsure, apply policy per step, execute and verify, speak briefly, record History.
 */
class Assistant(
    private val core: RelayCore,
    private val executor: Executor,
    private val history: History,
    private val speak: suspend (String) -> Unit,
    private val log: (String) -> Unit,
    private val planner: (suspend (String) -> PlannerOutcome)?,
    private val events: AssistantEvents,
) {
    var autonomy = Autonomy.Assist
    var session = VoiceSession.Idle
        private set

    suspend fun handle(utterance: String, confidence: Float, ask: Ask): List<StepReport> {
        val reports = mutableListOf<StepReport>()
        if (session.state != "listening") transition("activate", alwaysOn = session.alwaysOn)
        transition("speech_ended")
        transition("transcript_final")

        var plan: PlanResult = core.plan(utterance, isFinal = true, autonomy)

        if ((plan.steps.isEmpty() || plan.unresolved.isNotEmpty()) && planner != null) {
            transition("need_observation")
            transition("observation_ready")
            val po = planner.invoke(utterance)
            val mp = po.plan
            if (mp != null) {
                mp.rejected.forEach { log("  (model proposal rejected) $it") }
                if (mp.plan.steps.isEmpty() && mp.reply.isNotEmpty()) {
                    val answered = mp.kind == "answer"
                    record(utterance, if (answered) "Answer" else "Not supported yet", if (answered) Outcome.Completed else Outcome.Cancelled,
                        mp.reply, if (answered) "answered by the reasoning provider" else "the model found no supported action", 0, reports)
                    transition("respond")
                    finish(mp.reply)
                    return reports
                }
                if (mp.plan.steps.isNotEmpty()) plan = mp.plan
            } else if (po.error != null) {
                log("  (planner) ${po.error}")
            }
        }

        if (plan.steps.isEmpty()) {
            val unheard = plan.unresolved.firstOrNull() ?: utterance
            val say = "Sorry, I didn't understand “$unheard”. Try “open Messages” or “search YouTube for music”."
            record(utterance, "Not understood", Outcome.Cancelled, say, "no local command matched", 0, reports)
            transition("respond")
            finish(say)
            return reports
        }

        // Mis-hearing guard: if the recognizer was unsure and anything would change, read it back first.
        if (confidence < TRUSTED_CONFIDENCE && plan.steps.any { it.risk != "informational" }) {
            transition("need_clarification")
            val heardRight = YesNo.ask("I heard “$utterance”. Is that right?", ask)
            transition("clarification_answered")
            if (heardRight != true) {
                record(utterance, "Not run: possibly mis-heard", Outcome.Cancelled, "Okay, say it again.", "recognizer confidence ${"%.2f".format(confidence)}", 0, reports)
                transition("respond")
                finish("Okay, say it again.")
                return reports
            }
        }

        val spoken = mutableListOf<String>()
        for ((i, step) in plan.steps.withIndex()) {
            val isLast = i == plan.steps.lastIndex
            when (step.action) {
                RelayAction.StopListening -> {
                    record(utterance, step.describe, Outcome.Completed, "Stopped listening.", "user request", 0, reports)
                    events.stopListeningRequested()
                    return reports
                }
                RelayAction.Stop -> {
                    transition("interrupt")
                    transition("settle")
                    return reports
                }
                else -> Unit
            }

            when (val d = step.decision) {
                is Decision.Deny -> {
                    record(utterance, step.describe, Outcome.Cancelled, d.reason, "denied by policy", 0, reports)
                    spoken += d.reason
                    transition(if (i == 0) "respond" else "verification_failed")
                    finish(spoken.joinToString(" "))
                    return reports
                }
                is Decision.Confirm -> {
                    transition("plan_ready", needsConfirmation = true)
                    val yes = YesNo.ask(d.prompt, ask)
                    if (yes != true) {
                        record(utterance, step.describe, Outcome.Cancelled, "Okay, I won't.", if (yes == null) "no clear answer" else "declined by user", 0, reports)
                        spoken += "Okay, I won't."
                        transition("declined")
                        finish(spoken.joinToString(" "))
                        return reports
                    }
                    transition("confirmed")
                }
                Decision.Allow -> transition("plan_ready", needsConfirmation = false)
            }

            events.stepStarted(i, plan.steps.size, step.describe)
            val started = System.currentTimeMillis()
            var result: ActionResult = executor.execute(step.action)
            transition("dispatched")
            result.suggestion?.let { suggestion ->
                val accept = YesNo.ask(result.spoken, ask)
                result = if (accept == true) executor.launch(suggestion) else result.copy(outcome = Outcome.Cancelled, spoken = "Okay.")
            }
            val ms = (System.currentTimeMillis() - started).toInt()
            record(utterance, step.describe, result.outcome, result.spoken, result.detail, ms, reports)
            if (result.spoken.isNotEmpty()) spoken += result.spoken

            val failed = result.outcome != Outcome.Completed
            if (failed && !isLast) {
                spoken += "I stopped there."
                transition("verification_failed")
                finish(spoken.joinToString(" "))
                return reports
            }
            if (isLast) transition(if (failed) "verification_failed" else "verified")
        }
        plan.unresolved.firstOrNull()?.let { spoken += "I didn't understand “$it”." }
        finish(spoken.joinToString(" "))
        return reports
    }

    private suspend fun finish(text: String) {
        if (text.isNotBlank()) {
            log("relay: $text")
            speak(text)
        }
        transition("speech_finished")
        transition("settle")
        events.finished()
    }

    private fun record(utterance: String, description: String, outcome: Outcome, spoken: String, detail: String, ms: Int, reports: MutableList<StepReport>) {
        history.add(utterance, description, outcome, detail, ms)
        val report = StepReport(description, outcome, spoken, detail)
        reports += report
        events.stepRecorded(report)
        log("  [${outcome.name.lowercase()}] $description — $detail ($ms ms)")
    }

    /** Advance the shared voice state machine; an invalid transition is logged, never fatal. */
    fun transition(event: String, needsConfirmation: Boolean? = null, alwaysOn: Boolean? = null) {
        val e = JSONObject().put("event", event)
        needsConfirmation?.let { e.put("needs_confirmation", it) }
        alwaysOn?.let { e.put("always_on", it) }
        try {
            val next = core.voiceStep(session, e)
            if (next != session) {
                session = next
                events.stateChanged(next)
            }
        } catch (ex: RelayCoreException) {
            log("  (state) ${ex.message}")
        }
    }

    companion object {
        /** Below this recognizer confidence, Relay repeats what it heard before acting. */
        const val TRUSTED_CONFIDENCE = 0.55f
    }
}

/** What a UI / overlay listens to. All calls may come from a background thread. */
interface AssistantEvents {
    fun stateChanged(session: VoiceSession) {}
    fun stepStarted(index: Int, total: Int, description: String) {}
    fun stepRecorded(report: StepReport) {}
    fun finished() {}
    fun stopListeningRequested() {}
}
