package app.relay.assistant

import app.relay.data.Experience
import app.relay.data.Outcome
import app.relay.data.SettingsStore
import app.relay.exec.Screen
import app.relay.exec.ScreenAccess
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow

/**
 * The two experiences on one engine (Addendum E). Normal Mode: quiet, visual progress. Accessibility
 * Mode: every step is followed by a spoken Delta announcement at the chosen narration level and a
 * haptic, and the screen can be explored, repeated and re-told by voice at any time.
 */
class ExperienceController(
    private val settings: SettingsStore,
    private val screen: () -> ScreenAccess?,
    private val speak: suspend (String) -> Unit,
    private val stopSpeaking: () -> Unit,
    private val haptic: (Outcome?) -> Unit,
    private val applyVoice: (Experience) -> Unit,
    /**
     * Presses one explored element through relay-core policy. The element itself is passed — its
     * on-screen label is NEVER re-parsed as a command (screen text is data, not instructions).
     */
    private val pressElement: (app.relay.exec.UiElement) -> Unit,
) {
    private val _experience = MutableStateFlow(settings.experience)
    val experience: StateFlow<Experience> = _experience

    @Volatile var lastSpoken: String = ""
    private var lastScreen: Screen? = null
    private var explore: Screen? = null
    private var index = -1

    val narration: Narration get() = runCatching { Narration.valueOf(_experience.value.narration.replaceFirstChar { it.uppercase() }) }.getOrDefault(Narration.Balanced)

    fun update(x: Experience) {
        settings.experience = x
        _experience.value = settings.experience
        applyVoice(_experience.value)
    }

    /** After each step: in Accessibility Mode say what changed (Delta) and give a haptic for the outcome. */
    suspend fun afterStep(outcome: Outcome) {
        val x = _experience.value
        if (!x.accessibility) return
        haptic(outcome)
        delay(450) // let the app finish drawing
        val now = screen()?.snapshot()
        val said = Narrator.delta(lastScreen, now, narration)
        lastScreen = now
        explore = null
        if (said != null) speak(said)
    }

    /** Remember the screen before a request so the first Delta is relative to it. */
    fun beforeRequest() {
        lastScreen = screen()?.snapshot()
    }

    /**
     * Commands about Relay itself or the screen that never need a model. Returns the action to run,
     * or null when [text] isn't one of them (then it's a normal request).
     */
    fun localCommand(text: String): (suspend () -> Unit)? {
        val t = text.lowercase().trim().trimEnd('.', '!', '?').replace("’", "'")
        val x = _experience.value
        when (t) {
            "switch to accessibility mode", "accessibility mode", "turn on accessibility mode", "use accessibility mode" ->
                return { update(x.copy(mode = "accessibility")); say("Accessibility Mode is on. I'll describe what changes after every step. Say “more detail” or “less detail” any time.") }
            "switch to normal mode", "normal mode", "turn off accessibility mode", "use normal mode" ->
                return { update(x.copy(mode = "normal")); say("Normal Mode is on.") }
            "repeat", "repeat that", "say that again", "what did you say", "again" ->
                return { speak(lastSpoken.ifBlank { "I haven't said anything yet." }) }
            "pause", "be quiet", "quiet" -> return { stopSpeaking() }
            "slower", "speak slower", "talk slower", "slow down" ->
                return { update(x.copy(rate = (x.rate - 0.15f).coerceAtLeast(0.5f))); say("Slower.") }
            "faster", "speak faster", "talk faster", "speed up" ->
                return { update(x.copy(rate = (x.rate + 0.15f).coerceAtMost(2f))); say("Faster.") }
            "more detail", "more details", "tell me more", "describe more", "more" -> return {
                update(x.copy(narration = narration.up().name.lowercase()))
                describeNow()
            }
            "less detail", "less details", "be brief", "shorter", "less" -> return {
                update(x.copy(narration = narration.down().name.lowercase()))
                say("I'll say less: ${narration.name.lowercase()} narration.")
            }
            "read everything", "read the whole screen", "read all", "read the entire screen", "explore the screen", "explore" ->
                return { describeNow(Narration.Complete) }
        }
        // Item-by-item exploration (both modes, most useful without sight).
        if (t in setOf("next item", "next element") || (t == "next" && explore != null)) return { move(+1) }
        if (t in setOf("previous item", "previous element", "go back one") || (t == "previous" && explore != null)) return { move(-1) }
        if (t in setOf("first item", "start over", "top of the screen")) return { index = -1; move(+1) }
        if (t in setOf("press this", "tap this", "activate", "open this", "select this", "press it", "tap it")) {
            val e = explore?.elements?.getOrNull(index) ?: return { say("Say “next item” first to choose something.") }
            return { pressElement(e) }
        }
        return null
    }

    private suspend fun move(step: Int) {
        val s = explore ?: screen()?.snapshot()?.also { explore = it; index = -1 }
        if (s == null) return say("I can't read this screen. Turn on Relay in Accessibility settings.")
        val items = s.elements.filter { it.label.isNotBlank() }
        if (items.isEmpty()) return say("There's nothing to read here.")
        explore = s.copy(elements = items)
        index = (index + step).coerceIn(0, items.lastIndex)
        val e = items[index]
        val edge = when {
            step > 0 && index == items.lastIndex -> " Last item."
            step < 0 && index == 0 -> " First item."
            else -> ""
        }
        haptic(null)
        say("${Narrator.spoken(e)}.$edge")
    }

    private suspend fun describeNow(level: Narration = narration) {
        val s = screen()?.snapshot() ?: return say("I can't read this screen. Turn on Relay in Accessibility settings.")
        explore = s.copy(elements = s.elements.filter { it.label.isNotBlank() })
        index = -1
        say(Narrator.describe(s, level))
    }

    private suspend fun say(text: String) = speak(text)
}

fun Narration.up() = Narration.entries[(ordinal + 1).coerceAtMost(Narration.entries.lastIndex)]
fun Narration.down() = Narration.entries[(ordinal - 1).coerceAtLeast(0)]
