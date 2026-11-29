package app.relay.service

import android.accessibilityservice.AccessibilityService
import android.content.Context
import android.graphics.PixelFormat
import android.graphics.Typeface
import android.media.AudioManager
import android.os.Build
import android.os.Bundle
import android.os.VibrationEffect
import android.os.Vibrator
import android.view.Gravity
import android.view.KeyEvent
import android.view.WindowManager
import android.view.accessibility.AccessibilityEvent
import android.view.accessibility.AccessibilityNodeInfo
import app.relay.RelayApp
import app.relay.data.Outcome
import app.relay.exec.ScreenAccess
import app.relay.exec.TypeResult
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch
import java.lang.ref.WeakReference

/**
 * Relay's accessibility service (declared as an accessibility tool). It:
 *  - turns always-on listening on/off when volume up and volume down are pressed together,
 *  - shows the edge light while Relay is on and the notch-like pop for progress and results,
 *  - types dictated text into the focused field (never password fields),
 *  - reports which app is in front so actions can be verified.
 * It does not read screen content for any other purpose and sends nothing anywhere.
 */
class RelayAccessibilityService : AccessibilityService(), ScreenAccess {

    @Volatile override var foregroundPackage: String? = null
        private set
    @Volatile override var windowChanges: Long = 0
        private set

    private val chord = VolumeChord()
    private val reader by lazy { ScreenReader(this) { pkg -> appLabel(pkg) } }
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)
    private var edge: EdgeLightView? = null
    private var pop: PopView? = null
    private var highlightView: HighlightView? = null

    override fun onServiceConnected() {
        super.onServiceConnected()
        instance = WeakReference(this)
        android.util.Log.i("Relay", "accessibility service connected")
        foregroundPackage = rootInActiveWindow?.packageName?.toString()
        addOverlays()
        val host = (application as RelayApp).host
        scope.launch {
            host.state.map { it.listening }.distinctUntilChanged().combine(host.edgeLight) { on, enabled -> on && enabled }
                .distinctUntilChanged().collect { edge?.show(it) }
        }
        scope.launch { host.state.collect { edge?.setLevel(it.level) } }
        scope.launch {
            host.state.map { Triple(it.step, it.total, it.stepText) }.distinctUntilChanged().collect { (step, total, text) ->
                if (step > 0) pop?.working(step, total, text) else pop?.idle()
            }
        }
        scope.launch { host.cards.collect { pop?.result(it.text, it.outcome) } }
    }

    override fun onAccessibilityEvent(event: AccessibilityEvent) {
        when (event.eventType) {
            AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED, AccessibilityEvent.TYPE_WINDOWS_CHANGED -> {
                windowChanges++
                // The system UI (shade, volume panel) and Relay's own overlays don't count as "the app in front".
                val pkg = event.packageName?.toString()
                if (pkg != null && pkg != "com.android.systemui" && pkg != packageName) {
                    rootInActiveWindow?.packageName?.toString()?.let { foregroundPackage = it } ?: run { foregroundPackage = pkg }
                }
            }
        }
    }

    override fun onKeyEvent(event: KeyEvent): Boolean {
        val isUp = event.keyCode == KeyEvent.KEYCODE_VOLUME_UP
        if (!isUp && event.keyCode != KeyEvent.KEYCODE_VOLUME_DOWN) return false
        return when (val d = chord.onKey(isUp, event.action == KeyEvent.ACTION_DOWN, event.repeatCount, event.eventTime)) {
            VolumeChord.Decision.Consume -> true
            VolumeChord.Decision.Toggle -> {
                (application as RelayApp).host.toggleListening()
                true
            }
            is VolumeChord.Decision.Adjust -> {
                // Replay the lone press as the normal volume key would (same stream choice, same panel).
                getSystemService(AudioManager::class.java).adjustSuggestedStreamVolume(
                    if (d.up) AudioManager.ADJUST_RAISE else AudioManager.ADJUST_LOWER,
                    AudioManager.USE_DEFAULT_STREAM_TYPE, AudioManager.FLAG_SHOW_UI)
                true
            }
        }
    }

    override fun onInterrupt() = Unit

    /** Turned off in Settings (or re-bound): stop acting through this connection at once. */
    override fun onUnbind(intent: android.content.Intent?): Boolean {
        if (instance?.get() === this) instance = null
        android.util.Log.i("Relay", "accessibility service unbound")
        return super.onUnbind(intent)
    }

    override fun onDestroy() {
        scope.cancel()
        removeOverlays()
        if (instance?.get() === this) instance = null
        super.onDestroy()
    }

    // ---------------------------------------------------------------- ScreenAccess

    override fun back() = performGlobalAction(GLOBAL_ACTION_BACK)

    override fun home() = performGlobalAction(GLOBAL_ACTION_HOME)

    override fun typeIntoFocused(text: String): TypeResult {
        val node = findFocus(AccessibilityNodeInfo.FOCUS_INPUT) ?: return TypeResult.Refused("There's no text field selected to type into.")
        if (node.isPassword) return TypeResult.Refused("That's a password field, so I won't type into it.")
        if (!node.isEditable) return TypeResult.Refused("The selected item isn't a text field.")
        val existing = if (node.isShowingHintText) "" else node.text?.toString().orEmpty()
        val combined = existing + text
        val args = Bundle().apply { putCharSequence(AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE, combined) }
        if (!node.performAction(AccessibilityNodeInfo.ACTION_SET_TEXT, args)) return TypeResult.Refused("That field didn't accept typing.")
        node.refresh()
        return TypeResult.Typed(node.text?.toString().orEmpty())
    }

    override fun snapshot(): app.relay.exec.Screen? = reader.snapshot()

    override suspend fun tap(id: Int, long: Boolean, expectedLabel: String): String? =
        (reader.tap(id, long, expectedLabel) as? ScreenReader.Outcome.Refused)?.reason

    override fun peekSignature(): Int? = reader.peekSignature()

    override fun setText(id: Int, text: String): Pair<String?, String?> =
        reader.setText(id, text).let { (o, t) -> (o as? ScreenReader.Outcome.Refused)?.reason to t }

    override suspend fun scroll(direction: String, id: Int?): String? = (reader.scroll(direction, id) as? ScreenReader.Outcome.Refused)?.reason

    override fun pressEnter(): String? = (reader.pressEnter() as? ScreenReader.Outcome.Refused)?.reason

    override fun highlight(id: Int) {
        val b = reader.bounds(id) ?: return
        highlightView?.post { highlightView?.flash(b) }
    }

    private fun appLabel(pkg: String): String = runCatching {
        packageManager.getApplicationLabel(packageManager.getApplicationInfo(pkg, 0)).toString()
    }.getOrDefault(pkg)

    // ---------------------------------------------------------------- overlays

    private fun addOverlays() {
        val wm = getSystemService(WindowManager::class.java)
        val fonts = Fonts.load(this)
        val flags = WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or WindowManager.LayoutParams.FLAG_NOT_TOUCHABLE or
            WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN or WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS
        fun params(height: Int) = WindowManager.LayoutParams(
            WindowManager.LayoutParams.MATCH_PARENT, height,
            WindowManager.LayoutParams.TYPE_ACCESSIBILITY_OVERLAY, flags, PixelFormat.TRANSLUCENT,
        ).apply {
            gravity = Gravity.TOP
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
                layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
            }
        }
        edge = EdgeLightView(this).also { wm.addView(it, params(WindowManager.LayoutParams.MATCH_PARENT)) }
        highlightView = HighlightView(this).also { wm.addView(it, params(WindowManager.LayoutParams.MATCH_PARENT)) }
        pop = PopView(this, fonts.sans, fonts.mono).also {
            wm.addView(it, params(WindowManager.LayoutParams.WRAP_CONTENT))
        }
    }

    private fun removeOverlays() {
        val wm = getSystemService(WindowManager::class.java)
        edge?.let { runCatching { wm.removeView(it) } }
        pop?.let { runCatching { wm.removeView(it) } }
        highlightView?.let { runCatching { wm.removeView(it) } }
        highlightView = null
        edge = null
        pop = null
    }

    companion object {
        @Volatile private var instance: WeakReference<RelayAccessibilityService>? = null

        /** Null when the user hasn't turned Relay on in Accessibility settings. */
        val access: ScreenAccess? get() = instance?.get()

        val isRunning: Boolean get() = instance?.get() != null

        /**
         * Felt without looking: a tick for "moved / done", a double tick for "didn't work / declined",
         * at the user's strength (off / light / strong). Null outcome = exploring moved one item.
         */
        fun feedback(outcome: Outcome?, strength: String) {
            if (strength == "off") return
            val ctx: Context = instance?.get() ?: RelayApp.instance
            val v = ctx.getSystemService(Vibrator::class.java) ?: return
            if (!v.hasVibrator()) return
            val strong = strength == "strong"
            val effect = when (outcome) {
                Outcome.Completed -> VibrationEffect.createOneShot(if (strong) 45 else 20, if (strong) 255 else 120)
                Outcome.Failed, Outcome.Cancelled -> VibrationEffect.createWaveform(longArrayOf(0, 30, 70, 30), intArrayOf(0, if (strong) 255 else 140, 0, if (strong) 255 else 140), -1)
                Outcome.Pending -> VibrationEffect.createOneShot(12, if (strong) 200 else 90)
                null -> VibrationEffect.createOneShot(8, if (strong) 160 else 70)
            }
            v.vibrate(effect)
        }

        /** A short tick when listening turns on, two when it turns off — felt without looking. */
        fun haptic(listening: Boolean) {
            val ctx: Context = instance?.get() ?: RelayApp.instance
            val v = ctx.getSystemService(Vibrator::class.java) ?: return
            if (!v.hasVibrator()) return
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                v.vibrate(VibrationEffect.createPredefined(if (listening) VibrationEffect.EFFECT_TICK else VibrationEffect.EFFECT_DOUBLE_CLICK))
            } else {
                v.vibrate(VibrationEffect.createOneShot(if (listening) 20 else 45, VibrationEffect.DEFAULT_AMPLITUDE))
            }
        }
    }
}

/** General Sans (when fetched into the build) and DM Mono, loaded from assets; null falls back to system fonts. */
object Fonts {
    data class Set(val sans: Typeface?, val sansMedium: Typeface?, val mono: Typeface?)

    @Volatile private var cached: Set? = null

    fun load(context: Context): Set = cached ?: Set(
        sans = asset(context, "fonts/GeneralSans-Regular.otf"),
        sansMedium = asset(context, "fonts/GeneralSans-Medium.otf"),
        mono = asset(context, "fonts/DMMono-Regular.ttf"),
    ).also { cached = it }

    private fun asset(context: Context, path: String): Typeface? =
        runCatching { Typeface.createFromAsset(context.assets, path) }.getOrNull()
}
