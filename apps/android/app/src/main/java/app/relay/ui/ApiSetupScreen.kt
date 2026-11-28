package app.relay.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicText
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.verticalScroll
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.unit.dp
import app.relay.RelayHost
import app.relay.data.Secrets
import app.relay.design.tokens.RelayTokens
import app.relay.providers.ProviderResult
import app.relay.providers.ReasoningService
import app.relay.speech.CloudSpeech
import app.relay.speech.SpeechKind
import app.relay.speech.SpeechProtocol
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** API setup: speech to text, voice, answering questions, display. Every control saves at once and does what it says. */
@Composable
fun ApiSetupScreen(host: RelayHost) {
    var version by remember { mutableIntStateOf(0) } // bump to re-read settings after a save
    val bump: () -> Unit = { version++ }
    Column(Modifier.verticalScroll(rememberScrollState())) {
        key(version) {
            Section("01", "Speech to text") { SpeechSection(host, SpeechKind.Stt, bump) }
            Section("02", "Voice") { SpeechSection(host, SpeechKind.Tts, bump) }
            Section("03", "Answering questions") { ReasoningSection(host, bump) }
            Section("04", "Display") { DisplaySection(host) }
            Section("05", "Mode and narration") { ExperienceSettings(host) }
        }
        Spacer(Modifier.height(24.dp))
    }
}

@Composable
private fun Section(number: String, title: String, content: @Composable () -> Unit) {
    val c = LocalColors.current
    Box(Modifier.fillMaxWidth().height(1.dp).background(c.divider))
    Row(Modifier.fillMaxWidth().padding(vertical = 16.dp)) {
        Label("No - $number", Modifier.width(56.dp).padding(top = 8.dp))
        Column(Modifier.weight(1f)) {
            Heading(title)
            Spacer(Modifier.height(8.dp))
            content()
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun SpeechSection(host: RelayHost, kind: SpeechKind, saved: () -> Unit) {
    val c = LocalColors.current
    val scope = rememberCoroutineScope()
    val s = host.settings.speech
    val id = if (kind == SpeechKind.Stt) s.sttProvider else s.ttsProvider
    val p = CloudSpeech.find(id) ?: CloudSpeech.Catalog[0]
    val cloud = p.protocol != SpeechProtocol.Device
    var result by remember { mutableStateOf("") }
    var testing by remember { mutableStateOf(false) }
    fun save(next: app.relay.data.SpeechSettings) {
        host.saveSpeech(next)
        saved()
    }

    val (ready, why) = host.speech.isReady(kind)
    Label(
        when {
            !cloud && kind == SpeechKind.Stt -> "This phone's recognizer · on-device where the phone supports it"
            !cloud -> "This phone's voice · works offline with installed voices"
            ready -> "Ready · ${p.name} · key saved"
            else -> why
        },
        color = if (cloud && !ready) c.warning else null,
    )
    Spacer(Modifier.height(12.dp))
    Label("Provider")
    FlowRow(Modifier.padding(vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        CloudSpeech.Catalog.forEach { option ->
            Pill(option.name, {
                if (option.id != id) {
                    save(if (kind == SpeechKind.Stt) s.copy(sttProvider = option.id, sttModel = null) else s.copy(ttsProvider = option.id, ttsModel = null, ttsVoice = null))
                    saved()
                }
            }, selected = option.id == id)
        }
    }
    if (!cloud) return

    Field("Model", if (kind == SpeechKind.Stt) s.sttModel else s.ttsModel, "Default: ${if (kind == SpeechKind.Stt) p.sttModel else p.ttsModel}") { v ->
        save(if (kind == SpeechKind.Stt) s.copy(sttModel = v) else s.copy(ttsModel = v))
    }
    if (kind == SpeechKind.Tts) Field("Voice", s.ttsVoice, "Default: ${p.voice}") { v -> save(s.copy(ttsVoice = v)) }
    Field(if (kind == SpeechKind.Stt) "Language · empty = detect" else "Language", if (kind == SpeechKind.Stt) s.sttLanguage else s.ttsLanguage,
        if (kind == SpeechKind.Stt) "for example en-IN" else "Default: en-IN") { v ->
        save(if (kind == SpeechKind.Stt) s.copy(sttLanguage = v) else s.copy(ttsLanguage = v))
    }
    if (p.id == "custom") Field("Address", s.customBaseUrl, "https://…") { v -> save(s.copy(customBaseUrl = v)) }
    if (p.id == "freellmapi") Field("FreeLLMAPI address (shared with questions)", host.settings.reasoning.freeUrl, "http://<your PC's address>:31415/v1") { v ->
        host.settings.reasoning = host.settings.reasoning.copy(freeUrl = v)
        saved()
    }
    // The key lives with the provider: one Sarvam or OpenAI key covers voice, speech to text and questions.
    Field("${p.name} key", null, if (host.secrets.exists(p.keyId)) "Saved in Android Keystore · paste to replace" else "Not saved · paste your key", secret = true) { v ->
        if (v != null) host.secrets.save(p.keyId, v)
        saved()
    }
    Toggle("Allow cloud providers", "Needed for any provider that isn't on this phone. Without it nothing is sent.", host.settings.reasoning.allowCloud) {
        host.settings.reasoning = host.settings.reasoning.copy(allowCloud = it)
        saved()
    }

    Label(
        if (kind == SpeechKind.Stt) "While Relay is listening, each thing you say is sent to ${p.name} to be written down. Actions are read back to you before they run."
        else "Everything Relay says is sent to ${p.name} to be spoken · this phone's voice if it fails",
        Modifier.padding(vertical = 8.dp),
    )
    Pill(if (kind == SpeechKind.Stt) "Test speech to text" else "Test voice", {
        testing = true
        result = "Testing…"
        scope.launch {
            val r = host.speechTest(kind)
            result = r.message
            testing = false
        }
    }, filled = true, enabled = !testing)
    if (result.isNotEmpty()) Body(result, Modifier.padding(top = 10.dp).semantics { liveRegion = LiveRegionMode.Polite }, secondary = true)
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun ReasoningSection(host: RelayHost, saved: () -> Unit) {
    val c = LocalColors.current
    val scope = rememberCoroutineScope()
    val r = host.settings.reasoning
    var selected by remember { mutableStateOf(r.providerId) }
    var test by remember { mutableStateOf<ProviderResult?>(null) }
    var testing by remember { mutableStateOf(false) }
    var keyText by remember { mutableStateOf("") }
    var keyVersion by remember { mutableIntStateOf(0) }

    val (configured, why) = host.reasoning.isConfigured()
    Label(if (configured) "Ready · ${ReasoningService.find(r.providerId)?.name} · ${r.model}" else why, color = if (configured) null else c.warning)
    Spacer(Modifier.height(12.dp))
    Label("Provider")
    FlowRow(Modifier.padding(vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        ReasoningService.Catalog.forEach { p ->
            Pill(p.name, {
                selected = p.id
                test = null
            }, selected = p.id == selected)
        }
    }
    val p = ReasoningService.find(selected) ?: return
    if (p.id == "custom") Field("Address", r.customBaseUrl, "https://…/v1") { v ->
        host.settings.reasoning = host.settings.reasoning.copy(customBaseUrl = v)
        saved()
    }
    if (p.id == "freellmapi") {
        Field("FreeLLMAPI address", r.freeUrl, "http://<your PC's address>:31415/v1") { v ->
            host.settings.reasoning = host.settings.reasoning.copy(freeUrl = v)
            saved()
        }
        Label("Pick model “auto” to let FreeLLMAPI choose a free model. Plain http is allowed only on your own network.", Modifier.padding(bottom = 4.dp))
    }

    key(keyVersion) {
        val stored = host.secrets.read(p.id)
        Label("${p.name} API key", Modifier.padding(top = 4.dp))
        Row(Modifier.padding(vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
            Box(Modifier.weight(1f).border(1.dp, c.outline, RoundedCornerShape(RelayTokens.Radius.input)).padding(14.dp)) {
                if (keyText.isEmpty()) Body("Paste a key", secondary = true)
                BasicTextField(
                    keyText, { keyText = it }, singleLine = true, textStyle = style(RelayTokens.Type.body),
                    visualTransformation = PasswordVisualTransformation(), cursorBrush = SolidColor(c.onBackground),
                    modifier = Modifier.fillMaxWidth().semantics { contentDescription = "${p.name} API key" },
                )
            }
            Spacer(Modifier.width(8.dp))
            Pill("Save", {
                if (keyText.isNotBlank()) {
                    host.secrets.save(p.id, keyText)
                    keyText = ""
                    keyVersion++
                    saved()
                }
            })
        }
        Row(verticalAlignment = Alignment.CenterVertically) {
            Label(if (stored == null) "Not saved" else "Saved in Android Keystore · ${Secrets.mask(stored)}")
            if (stored != null) {
                Spacer(Modifier.width(8.dp))
                Pill("Remove", {
                    host.secrets.delete(p.id)
                    keyVersion++
                    saved()
                })
            }
        }
    }

    Toggle("Allow cloud providers", "Sends your questions, and speech when chosen above, to the providers you pick.", r.allowCloud) {
        host.settings.reasoning = host.settings.reasoning.copy(allowCloud = it)
        saved()
    }

    Pill("Test connection", {
        testing = true
        scope.launch {
            test = withContext(Dispatchers.IO) { host.reasoning.test(p.id, host.settings.reasoning.customBaseUrl) }
            testing = false
        }
    }, filled = true, enabled = !testing)
    test?.let { t ->
        Body(t.message, Modifier.padding(vertical = 10.dp).semantics { liveRegion = LiveRegionMode.Polite }, secondary = true)
        if (t.ok && t.models.isNotEmpty()) {
            Label("Model")
            FlowRow(Modifier.padding(vertical = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                t.models.take(60).forEach { m ->
                    Pill(m, {
                        host.settings.reasoning = host.settings.reasoning.copy(providerId = p.id, model = m)
                        saved()
                    }, selected = r.providerId == p.id && r.model == m)
                }
            }
        }
    }
}

@Composable
private fun DisplaySection(host: RelayHost) {
    val edge by host.edgeLight.collectAsState()
    val hc by host.highContrast.collectAsState()
    Toggle("Edge light", "A glow around the screen whenever Relay is listening (needs Relay in Accessibility).", edge, host::setEdgeLight)
    Toggle("High contrast", "Pure black and white with stronger outlines.", hc, host::setHighContrast)
}

@Composable
internal fun Toggle(title: String, why: String, on: Boolean, onChange: (Boolean) -> Unit) {
    val c = LocalColors.current
    Row(
        Modifier.fillMaxWidth().toggleable(on, role = Role.Switch, onValueChange = onChange).padding(vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            BasicText(title, style = style(RelayTokens.Type.bodyStrong))
            Body(why, secondary = true)
        }
        Spacer(Modifier.width(12.dp))
        Box(
            Modifier.size(52.dp, 32.dp).background(if (on) c.info else c.surfaceHover, RoundedCornerShape(50))
                .border(1.dp, if (on) c.info else c.outline, RoundedCornerShape(50)),
            contentAlignment = if (on) Alignment.CenterEnd else Alignment.CenterStart,
        ) {
            Box(Modifier.padding(4.dp).size(24.dp).background(c.onBackground, RoundedCornerShape(50)))
        }
    }
}

@Composable
private fun Field(label: String, value: String?, hint: String, secret: Boolean = false, onSave: (String?) -> Unit) {
    val c = LocalColors.current
    var text by remember(value) { mutableStateOf(value.orEmpty()) }
    Label(label, Modifier.padding(top = 8.dp))
    Row(Modifier.padding(vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        Box(Modifier.weight(1f).border(1.dp, c.outline, RoundedCornerShape(RelayTokens.Radius.input)).padding(14.dp)) {
            if (text.isEmpty()) Body(hint, secondary = true)
            BasicTextField(
                text, { text = it }, singleLine = true, textStyle = style(RelayTokens.Type.body), cursorBrush = SolidColor(c.onBackground),
                visualTransformation = if (secret) PasswordVisualTransformation() else VisualTransformation.None,
                modifier = Modifier.fillMaxWidth().semantics { contentDescription = "$label. $hint" },
            )
        }
        if (text != value.orEmpty()) {
            Spacer(Modifier.width(8.dp))
            Pill("Save", { onSave(text.trim().ifEmpty { null }) })
        }
    }
}
