package app.relay.ui

import android.view.accessibility.AccessibilityManager
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicText
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.relay.RelayHost
import app.relay.design.tokens.RelayTokens

/**
 * First run: choose how Relay works. Usable without sight: big targets, a spoken welcome when no
 * screen reader is running (TalkBack reads it itself otherwise), and either choice can be changed
 * later by voice ("switch to normal mode").
 */
@Composable
fun OnboardingScreen(host: RelayHost) {
    val c = LocalColors.current
    val context = LocalContext.current
    LaunchedEffect(Unit) {
        val talkBack = context.getSystemService(AccessibilityManager::class.java)?.isTouchExplorationEnabled == true
        if (!talkBack) {
            host.speak("Welcome to Relay. Choose how you'd like to use it. The top half of the screen is Accessibility Mode, made to be used without seeing the screen. The bottom half is Normal Mode. Tap either one. You can switch any time by saying switch mode.")
        }
    }
    Column(Modifier.fillMaxSize().background(c.background).safeDrawingPadding().padding(20.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
        Wordmark(height = 40.dp)
        Heading("How would you like to use Relay?")
        ModeChoice(
            "Accessibility Mode",
            "Made to be used without seeing the screen. Relay tells you what changed after every step, reads screens by importance, lets you explore item by item, and confirms everything by voice. Works alongside TalkBack.",
            Modifier.weight(1f),
        ) { host.experience.update(host.settings.experience.copy(mode = "accessibility", narration = "balanced")) }
        ModeChoice(
            "Normal Mode",
            "Talk, tap or type. Relay works quietly with visual progress, highlights what it presses and shows results as cards.",
            Modifier.weight(1f),
        ) { host.experience.update(host.settings.experience.copy(mode = "normal")) }
    }
}

@Composable
private fun ModeChoice(title: String, body: String, modifier: Modifier, onChoose: () -> Unit) {
    val c = LocalColors.current
    Column(
        modifier.fillMaxWidth().border(2.dp, c.outline, RoundedCornerShape(RelayTokens.Radius.sheet))
            .androidxClickable("Choose $title", onChoose).padding(24.dp),
        verticalArrangement = Arrangement.Center,
    ) {
        BasicText(title, style = style(RelayTokens.Type.title))
        Spacer(Modifier.height(8.dp))
        Body(body, secondary = true)
    }
}

/**
 * Accessibility Mode home: a few large, always-present controls instead of a dense screen; the
 * status line is a live region so TalkBack announces every change, and everything is also doable by voice.
 */
@Composable
fun AccessibleHome(host: RelayHost, onSettings: () -> Unit, onHistory: () -> Unit, needsSetup: Boolean, onSetup: () -> Unit) {
    val c = LocalColors.current
    val state by host.state.collectAsState()
    val status = when {
        state.question != null -> "Question: ${state.question} Say yes or no, or use the buttons."
        state.step > 0 -> "Working. Step ${state.step}: ${state.stepText}"
        state.busy -> "Working."
        state.listening -> "Listening. Say what you'd like to do."
        else -> "Not listening. Press volume up and volume down together, or the button below."
    }
    Column(Modifier.fillMaxSize().background(c.background).safeDrawingPadding().padding(20.dp).verticalScroll(rememberScrollState()),
        verticalArrangement = Arrangement.spacedBy(14.dp)) {
        Heading("Relay")
        BasicText(status, Modifier.semantics { liveRegion = LiveRegionMode.Polite }, style = style(RelayTokens.Type.headline))
        state.problem?.let { Body(it, Modifier.semantics { liveRegion = LiveRegionMode.Assertive }) }
        if (state.question != null) {
            BigButton("Yes", filled = true) { host.answer(true) }
            BigButton("No") { host.answer(false) }
        }
        BigButton(if (state.listening) "Stop listening" else "Start listening", filled = state.question == null) {
            if (state.listening) host.stopListening() else host.startListening()
        }
        BigButton("What's on my screen?") { host.submit("what's on my screen") }
        BigButton("Repeat what Relay said") { host.submit("repeat") }
        if (state.busy) BigButton("Stop the current task") { host.interrupt() }
        if (needsSetup) BigButton("Finish setting up Relay") { onSetup() }
        BigButton("History") { onHistory() }
        BigButton("Settings and API keys") { onSettings() }
    }
}

@Composable
private fun BigButton(text: String, filled: Boolean = false, onClick: () -> Unit) {
    Pill(text, onClick, Modifier.fillMaxWidth().heightIn(min = 64.dp), filled = filled)
}

/** API setup section 05: everything about how Relay talks and looks, for both modes. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun ExperienceSettings(host: RelayHost) {
    val x by host.experience.experience.collectAsState()
    fun set(block: (app.relay.data.Experience) -> app.relay.data.Experience) = host.experience.update(block(x))
    Label("Mode")
    FlowRow(Modifier.padding(vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Pill("Accessibility Mode", { set { it.copy(mode = "accessibility") } }, selected = x.mode == "accessibility")
        Pill("Normal Mode", { set { it.copy(mode = "normal") } }, selected = x.mode == "normal")
    }
    Choice("How much Relay says about screens", listOf("essential" to "Essential", "balanced" to "Balanced", "detailed" to "Detailed", "complete" to "Everything"), x.narration) { v -> set { it.copy(narration = v) } }
    Choice("Speaking speed", listOf("0.75" to "Slow", "1.0" to "Normal", "1.25" to "Fast", "1.5" to "Faster", "2.0" to "Fastest"), "%.2f".format(x.rate).trimEnd('0').trimEnd('.').let { if (it == "1") "1.0" else it }) { v -> set { it.copy(rate = v.toFloat()) } }
    Choice("Vibration", listOf("off" to "Off", "light" to "Light", "strong" to "Strong"), x.haptics) { v -> set { it.copy(haptics = v) } }
    Choice("Text size in Relay", listOf("1.0" to "100%", "1.25" to "125%", "1.5" to "150%", "2.0" to "200%"), x.textScale.toString()) { v -> set { it.copy(textScale = v.toFloat()) } }
    Choice("Voice language", listOf("" to "Phone's language", "en-IN" to "English (India)", "en-US" to "English (US)", "hi-IN" to "Hindi", "te-IN" to "Telugu", "ta-IN" to "Tamil"), x.language.orEmpty()) { v -> set { it.copy(language = v.ifBlank { null }) } }
    Toggle("Private audio", "Speak through the earpiece or headphones, never the loudspeaker.", x.privateAudio) { v -> set { it.copy(privateAudio = v) } }
    Toggle("Work with TalkBack", "Use the accessibility volume, so TalkBack's volume and ducking apply to Relay too.", x.screenReaderStream) { v -> set { it.copy(screenReaderStream = v) } }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Choice(title: String, options: List<Pair<String, String>>, current: String, onPick: (String) -> Unit) {
    Label(title, Modifier.padding(top = 10.dp))
    FlowRow(Modifier.padding(vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        options.forEach { (value, name) -> Pill(name, { onPick(value) }, selected = value == current) }
    }
}
