package app.relay.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicText
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.relay.RelayHost
import app.relay.data.HistoryEntry
import app.relay.data.Outcome
import app.relay.design.tokens.RelayTokens
import app.relay.providers.ReasoningService
import app.relay.speech.CloudSpeech
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

@Composable
fun MainScreen(
    host: RelayHost,
    refreshKey: Int,
    setup: SetupStatus,
    onRequestMic: () -> Unit,
    onRequestNotifications: () -> Unit,
    onOpenAccessibility: () -> Unit,
    initialTab: Int = 0,
    onBack: (() -> Unit)? = null,
) {
    val c = LocalColors.current
    val state by host.state.collectAsState()
    var tab by rememberSaveable(initialTab) { mutableStateOf(initialTab) }

    Column(
        Modifier.fillMaxSize().background(c.background).safeDrawingPadding().imePadding().padding(horizontal = 20.dp),
    ) {
        Row(Modifier.fillMaxWidth().padding(top = 16.dp, bottom = 12.dp), verticalAlignment = Alignment.CenterVertically) {
            Wordmark(height = 34.dp)
            Spacer(Modifier.weight(1f))
            Label(if (state.listening) "Listening" else "Off", color = if (state.listening) c.info else c.textSecondary)
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            onBack?.let { Pill("Back", it) }
            Pill("History", { tab = 0 }, selected = tab == 0)
            Pill("API setup", { tab = 1 }, selected = tab == 1)
        }
        Spacer(Modifier.height(16.dp))

        state.problem?.let { Problem(it) }

        Box(Modifier.weight(1f)) {
            if (tab == 0) HistoryTab(host, refreshKey, setup, onRequestMic, onRequestNotifications, onOpenAccessibility)
            else ApiSetupScreen(host)
        }

        state.question?.let { q ->
            Column(Modifier.fillMaxWidth().padding(vertical = 8.dp).semantics { liveRegion = LiveRegionMode.Assertive }) {
                Body(q)
                Row(Modifier.padding(top = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    Pill("Yes", { host.answer(true) }, filled = true)
                    Pill("No", { host.answer(false) })
                }
            }
        }
        if (state.step > 0) {
            Label((if (state.total > 0) "Step ${state.step} of ${state.total} · " else "Step ${state.step} · ") + state.stepText, Modifier.padding(vertical = 6.dp).semantics { liveRegion = LiveRegionMode.Polite }, color = c.info)
        }
        CommandBox(onSubmit = host::submit)
        Row(Modifier.fillMaxWidth().padding(vertical = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Pill(
                if (state.listening) "Stop listening" else "Start listening",
                { if (state.listening) host.stopListening() else if (setup.microphone) host.startListening() else onRequestMic() },
                Modifier.weight(1f), filled = true,
            )
            if (state.busy) Pill("Stop", host::interrupt)
        }
    }
}

@Composable
private fun Problem(text: String) {
    val c = LocalColors.current
    Row(
        Modifier.fillMaxWidth().padding(bottom = 12.dp).border(1.dp, c.warning, RoundedCornerShape(RelayTokens.Radius.container)).padding(14.dp)
            .semantics { liveRegion = LiveRegionMode.Assertive },
        verticalAlignment = Alignment.CenterVertically,
    ) {
        BasicText("!", style = style(RelayTokens.Type.bodyStrong).copy(color = c.warning))
        Spacer(Modifier.width(12.dp))
        Body(text)
    }
}

@Composable
private fun HistoryTab(
    host: RelayHost,
    refreshKey: Int,
    setup: SetupStatus,
    onRequestMic: () -> Unit,
    onRequestNotifications: () -> Unit,
    onOpenAccessibility: () -> Unit,
) {
    val changed by host.historyChanged.collectAsState()
    var entries by remember { mutableStateOf(emptyList<HistoryEntry>()) }
    var completed by remember { mutableStateOf(0) }
    LaunchedEffect(changed, refreshKey) {
        withContext(Dispatchers.IO) {
            entries = host.history.recent()
            completed = host.history.completedCount()
        }
    }
    LazyColumn(verticalArrangement = Arrangement.spacedBy(0.dp)) {
        if (!setup.complete) item { Checklist(setup, onRequestMic, onRequestNotifications, onOpenAccessibility) }
        item {
            Column(Modifier.padding(bottom = 8.dp)) {
                Label("Verified actions")
                BasicText(completed.toString(), style = style(RelayTokens.Type.numeral), modifier = Modifier.semantics { contentDescription = "$completed verified actions" })
                FactRow("Shortcut", "Volume up + down together")
                FactRow("Speech", CloudSpeech.find(host.settings.speech.sttProvider)?.name ?: "This phone")
                FactRow("Questions", ReasoningService.find(host.settings.reasoning.providerId)?.name ?: "Not set up")
            }
        }
        if (entries.isEmpty()) {
            item {
                Column(Modifier.padding(top = 16.dp)) {
                    Heading("Nothing done yet.")
                    Body("Everything Relay does appears here, newest first, with whether it was confirmed to work.", secondary = true)
                }
            }
        }
        items(groupRequests(entries), key = { it.first().id }) { TranscriptCard(it) }
    }
}

/** Consecutive History steps of the same request (same words, close in time) form one transcript. */
private fun groupRequests(entries: List<HistoryEntry>): List<List<HistoryEntry>> {
    val groups = mutableListOf<MutableList<HistoryEntry>>()
    for (e in entries) {
        val g = groups.lastOrNull()
        if (g != null && g.last().utterance == e.utterance && kotlin.math.abs(g.last().at - e.at) < 10 * 60_000) g += e else groups += mutableListOf(e)
    }
    return groups
}

/** One request: what was asked, the overall result, and — expanded — every step with what was verified. */
@Composable
private fun TranscriptCard(steps: List<HistoryEntry>) {
    var open by rememberSaveable(steps.first().id) { mutableStateOf(false) }
    val ordered = steps.sortedBy { it.at }
    val final = ordered.last()
    Column(Modifier.fillMaxWidth().androidxClickable(if (open) "Hide steps" else "Show ${ordered.size} steps") { open = !open }) {
        HistoryRow(final.copy(description = "\u201c${final.utterance}\u201d"), headline = true, count = ordered.size)
        if (open) Column(Modifier.padding(start = 50.dp)) { ordered.forEach { HistoryRow(it) } }
    }
}

@Composable
private fun HistoryRow(e: HistoryEntry, headline: Boolean = false, count: Int = 1) {
    val c = LocalColors.current
    val (glyph, color, state) = when (e.outcome) {
        Outcome.Completed -> Triple("✓", c.success, "Done")
        Outcome.Failed -> Triple("✕", c.danger, "Didn't work")
        Outcome.Cancelled -> Triple("−", c.textSecondary, "Not done")
        Outcome.Pending -> Triple("!", c.warning, "Not confirmed")
    }
    val time = SimpleDateFormat("HH:mm", Locale.getDefault()).format(Date(e.at))
    Row(
        Modifier.fillMaxWidth().padding(vertical = 14.dp).clearAndSetSemantics { contentDescription = "${e.description}, $state, at $time. ${e.detail}" },
        verticalAlignment = Alignment.CenterVertically,
    ) {
        OutcomeBadge(glyph, color)
        Spacer(Modifier.width(14.dp))
        Column(Modifier.weight(1f)) {
            BasicText(e.description, style = style(RelayTokens.Type.headline), maxLines = 2, overflow = TextOverflow.Ellipsis)
            Label(if (headline) "$state · $count ${if (count == 1) "step" else "steps"}" else "$state · ${e.detail}", Modifier.padding(top = 4.dp))
        }
        Label(time, Modifier.padding(start = 12.dp))
    }
    Box(Modifier.fillMaxWidth().height(1.dp).background(c.divider))
}

@Composable
private fun Checklist(setup: SetupStatus, onRequestMic: () -> Unit, onRequestNotifications: () -> Unit, onOpenAccessibility: () -> Unit) {
    val c = LocalColors.current
    Column(Modifier.fillMaxWidth().padding(bottom = 20.dp).border(1.dp, c.divider, RoundedCornerShape(RelayTokens.Radius.container)).padding(16.dp)) {
        Heading("Set up Relay")
        Spacer(Modifier.height(8.dp))
        Step(setup.microphone, "Microphone", "So Relay can hear you while listening is on.", "Allow", onRequestMic)
        Step(setup.notifications, "Notifications", "Shows that Relay is listening, with a Stop button.", "Allow", onRequestNotifications)
        Step(setup.accessibility, "Relay in Accessibility",
            "Lets volume up + down start listening, shows the edge light and task pops, types for you, and checks that actions worked.",
            "Open settings", onOpenAccessibility)
    }
}

@Composable
private fun Step(done: Boolean, title: String, why: String, action: String, onClick: () -> Unit) {
    val c = LocalColors.current
    Row(Modifier.fillMaxWidth().padding(vertical = 10.dp), verticalAlignment = Alignment.CenterVertically) {
        OutcomeBadge(if (done) "✓" else "•", if (done) c.success else c.textSecondary)
        Spacer(Modifier.width(12.dp))
        Column(Modifier.weight(1f)) {
            BasicText(title, style = style(RelayTokens.Type.bodyStrong))
            Body(why, secondary = true)
        }
        if (!done) Pill(action, onClick, Modifier.padding(start = 8.dp))
    }
}

@Composable
private fun CommandBox(onSubmit: (String) -> Unit) {
    val c = LocalColors.current
    var text by remember { mutableStateOf("") }
    Box(
        Modifier.fillMaxWidth().border(1.dp, c.outline, RoundedCornerShape(RelayTokens.Radius.input)).padding(horizontal = 14.dp, vertical = 14.dp),
    ) {
        if (text.isEmpty()) Body("Type a command, or press volume up + down and speak", secondary = true)
        BasicTextField(
            value = text,
            onValueChange = { text = it },
            singleLine = true,
            textStyle = style(RelayTokens.Type.body),
            cursorBrush = SolidColor(c.onBackground),
            keyboardOptions = KeyboardOptions(imeAction = ImeAction.Send),
            keyboardActions = KeyboardActions(onSend = {
                if (text.isNotBlank()) onSubmit(text)
                text = ""
            }),
            modifier = Modifier.fillMaxWidth().semantics { contentDescription = "Type a command, then send" },
        )
    }
}
