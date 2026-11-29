package app.relay.exec

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.media.AudioManager
import android.net.Uri
import android.os.SystemClock
import android.view.KeyEvent
import app.relay.core.RelayAction
import app.relay.core.RelayCore
import app.relay.data.Outcome
import app.relay.providers.ReasoningService
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/** What the accessibility service lets Relay see and do. Null when the user hasn't turned it on. */
interface ScreenAccess {
    /** Package of the app in front, as last reported by the system. */
    val foregroundPackage: String?
    /** Increments on every window change (to observe that "back" did something). */
    val windowChanges: Long
    fun back(): Boolean
    fun home(): Boolean
    /** Appends text to the focused, non-password field; returns the field's text afterwards, or why not. */
    fun typeIntoFocused(text: String): TypeResult
    /** The app in front as numbered elements; null when it can't be read (or it's Relay itself). */
    fun snapshot(): Screen?
    /** Press (or hold) element [id] of the last snapshot if it's still the approved one ([expectedLabel]); null when done, else why not. */
    suspend fun tap(id: Int, long: Boolean, expectedLabel: String): String?
    /** What's on screen now, WITHOUT renumbering the elements actions refer to. */
    fun peekSignature(): Int?
    /** Replace the text of field [id]; (why not, field text afterwards). */
    fun setText(id: Int, text: String): Pair<String?, String?>
    suspend fun scroll(direction: String, id: Int?): String?
    fun pressEnter(): String?
    /** Briefly outline element [id] so a sighted user sees what Relay is about to press. */
    fun highlight(id: Int) {}
}

sealed interface TypeResult {
    data class Typed(val fieldText: String) : TypeResult
    data class Refused(val reason: String) : TypeResult
}

/** Result of one step. [suggestion] is a package Relay may offer when a name was close but not certain. */
data class ActionResult(val outcome: Outcome, val spoken: String, val detail: String, val suggestion: InstalledApp? = null)

/**
 * Performs Relay actions on Android and checks that they worked: the foreground app after opening,
 * the field's text after typing, the stream volume after changing it. When something can't be
 * checked (accessibility off), the outcome is Pending and Relay says so — never "done" on faith.
 */
class Executor(
    private val context: Context,
    private val core: RelayCore,
    private val apps: AppCatalog,
    private val reasoning: ReasoningService,
    private val screen: () -> ScreenAccess?,
) {
    private val audio = context.getSystemService(AudioManager::class.java)

    suspend fun execute(action: RelayAction): ActionResult = when (action) {
        is RelayAction.OpenApp -> openByName(action.app)
        is RelayAction.SwitchTo -> openByName(action.app)
        is RelayAction.CloseApp -> closeApp(action.app)
        RelayAction.CloseActiveWindow -> back()
        is RelayAction.OpenUrl -> openUrl(action.url, action.label)
        is RelayAction.WebSearch -> openUrl(action.url, "${action.site} results for “${action.query}”")
        is RelayAction.TypeText -> type(action.text)
        is RelayAction.Volume -> volume(action.change)
        is RelayAction.Media -> media(action.command)
        RelayAction.TellTime -> ActionResult(Outcome.Completed, "It's ${SimpleDateFormat("h:mm a", Locale.getDefault()).format(Date())}.", "local clock")
        RelayAction.TellDate -> ActionResult(Outcome.Completed, "It's ${SimpleDateFormat("EEEE, d MMMM", Locale.getDefault()).format(Date())}.", "local clock")
        is RelayAction.Ask -> withContext(Dispatchers.IO) { reasoning.ask(action.question) }.let {
            ActionResult(if (it.ok) Outcome.Completed else Outcome.Failed, it.message, if (it.ok) "answered by the reasoning provider" else "reasoning unavailable")
        }
        RelayAction.Stop, RelayAction.StopListening -> ActionResult(Outcome.Completed, "", "handled by the assistant")
        is RelayAction.Tap -> onScreen("press ${action.label}") { s -> s.highlight(action.target); delay(220); s.tap(action.target, long = false, action.label) }
        is RelayAction.LongPress -> onScreen("press and hold ${action.label}") { s -> s.highlight(action.target); delay(220); s.tap(action.target, long = true, action.label) }
        is RelayAction.Scroll -> onScreen("scroll") { s -> s.scroll(action.direction, action.target) }
        is RelayAction.SetText -> fill(action)
        is RelayAction.ComposeMessage -> compose(action)
        RelayAction.Back -> back()
        RelayAction.Home -> home()
        is RelayAction.PressKey -> if (action.key == "enter") onScreen("press Enter") { s -> s.pressEnter() }
            else ActionResult(Outcome.Failed, "Phones don't have a ${action.key} key I can press.", "key ${action.key} not available on Android")
        // Resolved to a real element (Tap) or answered by the assistant before execution.
        is RelayAction.TapLabel, RelayAction.DescribeScreen -> ActionResult(Outcome.Failed, "I couldn't find that on the screen.", "not resolved")
        is RelayAction.Unknown -> ActionResult(Outcome.Failed, "I can't do that on this phone yet.", "unknown action ${action.kind}")
    }

    /** Launch an app the user accepted as a suggestion. */
    suspend fun launch(app: InstalledApp): ActionResult = launchAndVerify(app)

    private suspend fun openByName(spoken: String): ActionResult {
        if (apps.apps.isEmpty()) withContext(Dispatchers.IO) { apps.refresh() }
        apps.byName(spoken)?.let { return launchAndVerify(it) }
        val matches = runCatching { core.resolveName(spoken, apps.apps.map { it.name }, 3) }.getOrDefault(emptyList())
        val best = matches.firstOrNull()
        return when {
            best == null || best.score < 0.5f -> ActionResult(Outcome.Failed, "I couldn't find an app called $spoken.", "no installed app matched")
            best.score >= 0.85f -> launchAndVerify(apps.byName(best.candidate)!!)
            else -> apps.byName(best.candidate)!!.let {
                ActionResult(Outcome.Pending, "Did you mean ${it.name}?", "closest match ${"%.2f".format(best.score)}", suggestion = it)
            }
        }
    }

    private suspend fun launchAndVerify(app: InstalledApp): ActionResult {
        val intent = context.packageManager.getLaunchIntentForPackage(app.packageName)
            ?: return ActionResult(Outcome.Failed, "${app.name} can't be opened from here.", "no launch intent")
        intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_RESET_TASK_IF_NEEDED)
        try {
            context.startActivity(intent)
        } catch (e: ActivityNotFoundException) {
            return ActionResult(Outcome.Failed, "${app.name} didn't open.", "activity not found")
        } catch (e: SecurityException) {
            return ActionResult(Outcome.Failed, "Android blocked opening ${app.name}.", "security exception")
        }
        return verifyForeground(app.packageName, "Opened ${app.name}.", app.name)
    }

    private suspend fun closeApp(spoken: String): ActionResult {
        val s = screen() ?: return needAccessibility("leave ${spoken}")
        val app = apps.byName(spoken) ?: apps.byName(runCatching { core.resolveName(spoken, apps.apps.map { it.name }, 1) }.getOrNull()?.firstOrNull()?.candidate ?: "")
            ?: return ActionResult(Outcome.Failed, "I couldn't find an app called $spoken.", "no installed app matched")
        if (s.foregroundPackage != app.packageName) {
            return ActionResult(Outcome.Cancelled, "${app.name} isn't the app in front.", "foreground is ${s.foregroundPackage}")
        }
        if (!s.home()) return ActionResult(Outcome.Failed, "Android didn't let me go to the home screen.", "global action refused")
        val left = waitFor(2500) { s.foregroundPackage != app.packageName }
        return if (left) ActionResult(Outcome.Completed, "Left ${app.name}.", "foreground changed to ${s.foregroundPackage}")
        else ActionResult(Outcome.Failed, "${app.name} is still in front.", "foreground unchanged")
    }

    private suspend fun back(): ActionResult {
        val s = screen() ?: return needAccessibility("go back")
        val before = s.windowChanges
        if (!s.back()) return ActionResult(Outcome.Failed, "Android didn't let me go back.", "global action refused")
        val changed = waitFor(1500) { s.windowChanges != before }
        return if (changed) ActionResult(Outcome.Completed, "Went back.", "window changed")
        else ActionResult(Outcome.Pending, "I pressed back, but the screen didn't seem to change.", "no window change observed")
    }

    /**
     * Do something on screen and check that the screen changed. Unchanged is reported honestly
     * ("not confirmed"); the agent loop then looks again and decides what to do next.
     */
    private suspend fun onScreen(what: String, act: suspend (ScreenAccess) -> String?): ActionResult {
        val s = screen() ?: return needAccessibility(what)
        val before = s.peekSignature() // never renumber elements between approval and action
        val pkgBefore = s.foregroundPackage
        act(s)?.let { reason -> return ActionResult(Outcome.Failed, reason, "refused: $what") }
        val changed = waitFor(1500) { s.foregroundPackage != pkgBefore || s.peekSignature() != before }
        return if (changed) ActionResult(Outcome.Completed, "", "screen changed after $what")
        else ActionResult(Outcome.Pending, "", "no visible change after $what")
    }

    private suspend fun fill(a: RelayAction.SetText): ActionResult {
        val s = screen() ?: return needAccessibility("fill in ${a.label}")
        val (why, text) = s.setText(a.target, a.text)
        if (why != null) return ActionResult(Outcome.Failed, why, "not filled")
        return if (text == a.text) ActionResult(Outcome.Completed, "", "field text read back")
        else ActionResult(Outcome.Pending, "I filled it, but the field shows something different.", "read back did not match")
    }

    /** Opens the default SMS or email app on a new message with the text already written (not sent). */
    private suspend fun compose(a: RelayAction.ComposeMessage): ActionResult {
        val intent = if (a.channel == "email") {
            Intent(Intent.ACTION_SENDTO, Uri.parse("mailto:")).putExtra(Intent.EXTRA_EMAIL, arrayOf(a.to)).putExtra(Intent.EXTRA_TEXT, a.text)
        } else {
            Intent(Intent.ACTION_SENDTO, Uri.fromParts("smsto", a.to.filter { it.isDigit() || it == '+' }, null)).putExtra("sms_body", a.text)
        }.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        val handler = intent.resolveActivity(context.packageManager)
            ?: return ActionResult(Outcome.Failed, "There's no ${if (a.channel == "email") "email" else "messaging"} app to write with.", "no handler")
        return try {
            context.startActivity(intent)
            verifyForeground(handler.packageName, "", "the message")
        } catch (e: ActivityNotFoundException) {
            ActionResult(Outcome.Failed, "I couldn't open a new message.", "activity not found")
        }
    }

    private suspend fun home(): ActionResult {
        val s = screen() ?: return needAccessibility("go home")
        val before = s.foregroundPackage
        if (!s.home()) return ActionResult(Outcome.Failed, "Android didn't let me go to the home screen.", "global action refused")
        return if (waitFor(2000) { s.foregroundPackage != before }) ActionResult(Outcome.Completed, "", "home screen")
        else ActionResult(Outcome.Pending, "", "foreground unchanged")
    }

    /** True when [name] matches an installed app well enough to open it without asking. */
    fun knowsApp(name: String): Boolean {
        if (apps.apps.isEmpty()) apps.refresh()
        if (apps.byName(name) != null) return true
        // Only a near-exact name opens an app directly ("crome" -> Chrome). "display settings" or
        // "selfie mode" are things to do INSIDE an app: the screen agent handles those.
        val best = runCatching { core.resolveName(name, apps.apps.map { it.name }, 1) }.getOrNull()?.firstOrNull()
        return best != null && best.score >= 0.85f
    }

    private suspend fun openUrl(url: String, label: String): ActionResult {
        val uri = Uri.parse(url)
        if (uri.scheme != "https") return ActionResult(Outcome.Failed, "I only open secure https addresses.", "scheme ${uri.scheme}")
        val intent = Intent(Intent.ACTION_VIEW, uri).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK).addCategory(Intent.CATEGORY_BROWSABLE)
        val handler = intent.resolveActivity(context.packageManager)
            ?: return ActionResult(Outcome.Failed, "There's no browser on this phone to open $label.", "no handler")
        return try {
            context.startActivity(intent)
            if (handler.packageName == "android") {
                // The system chooser: the user picks the app, so there is nothing to verify yet.
                ActionResult(Outcome.Pending, "Choose an app to open $label.", "chooser shown")
            } else {
                verifyForeground(handler.packageName, "Opened $label.", label)
            }
        } catch (e: ActivityNotFoundException) {
            ActionResult(Outcome.Failed, "I couldn't open $label.", "activity not found")
        }
    }

    private suspend fun type(text: String): ActionResult {
        val s = screen() ?: return needAccessibility("type")
        delay(300) // let a just-opened app put focus in its field
        return when (val r = s.typeIntoFocused(text)) {
            is TypeResult.Refused -> ActionResult(Outcome.Failed, r.reason, "not typed")
            is TypeResult.Typed -> if (r.fieldText.endsWith(text)) ActionResult(Outcome.Completed, "Typed it.", "field text read back")
            else ActionResult(Outcome.Pending, "I typed it, but the field shows something different.", "read back did not match")
        }
    }

    private suspend fun volume(change: String): ActionResult {
        val stream = AudioManager.STREAM_MUSIC
        val max = audio.getStreamMaxVolume(stream)
        val before = audio.getStreamVolume(stream)
        val direction = when (change) {
            "up" -> AudioManager.ADJUST_RAISE
            "down" -> AudioManager.ADJUST_LOWER
            "mute" -> AudioManager.ADJUST_MUTE
            "unmute" -> AudioManager.ADJUST_UNMUTE
            else -> return ActionResult(Outcome.Failed, "I don't know that volume change.", change)
        }
        audio.adjustStreamVolume(stream, direction, AudioManager.FLAG_SHOW_UI)
        delay(150)
        val after = audio.getStreamVolume(stream)
        val muted = audio.isStreamMute(stream)
        val percent = if (max > 0) after * 100 / max else 0
        return when (change) {
            "mute" -> if (muted) ActionResult(Outcome.Completed, "Muted.", "stream muted read back") else ActionResult(Outcome.Failed, "Volume didn't mute.", "not muted")
            "unmute" -> if (!muted) ActionResult(Outcome.Completed, "Sound is on, at $percent percent.", "volume $after/$max") else ActionResult(Outcome.Failed, "Still muted.", "muted")
            else -> when {
                after != before -> ActionResult(Outcome.Completed, "Volume is $percent percent.", "volume $before→$after of $max")
                change == "up" && after == max -> ActionResult(Outcome.Completed, "Volume is already at the maximum.", "at max")
                change == "down" && after == 0 -> ActionResult(Outcome.Completed, "Volume is already at zero.", "at zero")
                else -> ActionResult(Outcome.Failed, "The volume didn't change.", "volume $before unchanged (Do Not Disturb or a fixed-volume device?)")
            }
        }
    }

    private suspend fun media(command: String): ActionResult {
        val code = when (command) {
            "play_pause" -> KeyEvent.KEYCODE_MEDIA_PLAY_PAUSE
            "next" -> KeyEvent.KEYCODE_MEDIA_NEXT
            "previous" -> KeyEvent.KEYCODE_MEDIA_PREVIOUS
            else -> return ActionResult(Outcome.Failed, "I don't know that media command.", command)
        }
        val wasPlaying = audio.isMusicActive
        val t = SystemClock.uptimeMillis()
        audio.dispatchMediaKeyEvent(KeyEvent(t, t, KeyEvent.ACTION_DOWN, code, 0))
        audio.dispatchMediaKeyEvent(KeyEvent(t, t, KeyEvent.ACTION_UP, code, 0))
        if (command != "play_pause") return ActionResult(Outcome.Pending, "Sent.", "media key sent; track change not observable")
        val changed = waitFor(1200) { audio.isMusicActive != wasPlaying }
        return when {
            changed && wasPlaying -> ActionResult(Outcome.Completed, "Paused.", "music stopped playing")
            changed -> ActionResult(Outcome.Completed, "Playing.", "music started playing")
            else -> ActionResult(Outcome.Pending, "I sent play or pause, but nothing seems to have changed.", "music activity unchanged")
        }
    }

    private suspend fun verifyForeground(pkg: String, success: String, name: String): ActionResult {
        val s = screen() ?: return ActionResult(Outcome.Pending, "$success I can't check it worked until Relay is on in Accessibility settings.", "accessibility off: unverified")
        val inFront = waitFor(3000) { s.foregroundPackage == pkg }
        return if (inFront) ActionResult(Outcome.Completed, success, "foreground is $pkg")
        else ActionResult(Outcome.Failed, "$name didn't come to the front.", "foreground is ${s.foregroundPackage}")
    }

    private fun needAccessibility(what: String) =
        ActionResult(Outcome.Failed, "To $what, turn on Relay in Accessibility settings first.", "accessibility service off")

    private suspend fun waitFor(millis: Long, check: () -> Boolean): Boolean {
        var waited = 0L
        while (waited < millis) {
            if (check()) return true
            delay(100)
            waited += 100
        }
        return check()
    }
}
