package app.relay.service

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.GestureDescription
import android.graphics.Path
import android.graphics.Rect
import android.os.Build
import android.os.Bundle
import android.view.accessibility.AccessibilityNodeInfo
import android.view.accessibility.AccessibilityNodeInfo.AccessibilityAction
import app.relay.exec.Screen
import app.relay.exec.UiElement
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlin.coroutines.resume

/**
 * Reads the app in front through the accessibility tree (no screenshots) and acts on its elements
 * the way a person would: press, press and hold, fill a field, scroll, Enter. Elements are numbered
 * per snapshot; acting needs the snapshot the number came from, and a stale element is refused.
 */
class ScreenReader(private val service: AccessibilityService, private val appLabel: (String) -> String) {
    private var nodes: Map<Int, AccessibilityNodeInfo> = emptyMap()
    private var lastScreen: Screen? = null

    fun bounds(id: Int): IntArray? = lastScreen?.element(id)?.bounds

    fun snapshot(): Screen? = read(remember = true)

    /** What's on screen now WITHOUT renumbering the elements actions refer to. */
    fun peekSignature(): Int? = read(remember = false)?.signature

    private fun read(remember: Boolean): Screen? {
        val root = service.rootInActiveWindow ?: return null
        val pkg = root.packageName?.toString().orEmpty()
        if (pkg == service.packageName) return null // never Relay itself
        val elements = ArrayList<UiElement>()
        val map = HashMap<Int, AccessibilityNodeInfo>()
        walk(root, elements, map, insideItem = false, depth = 0)
        // The field that has keyboard focus, even when an app leaves it out of its tree.
        service.findFocus(AccessibilityNodeInfo.FOCUS_INPUT)?.takeIf { f -> f.isEditable && map.values.none { it == f } }?.let { f ->
            val id = elements.size + 1
            elements += UiElement(id, if (f.isPassword) "password" else "field", ownLabel(f).ifBlank { "text field" }, states(f) + "focused", true, true, false)
            map[id] = f
        }
        val title = root.window?.title?.toString().orEmpty().takeIf { it != appLabel(pkg) }.orEmpty()
        val screen = Screen(appLabel(pkg), pkg, title, elements)
        if (remember) {
            // Only a snapshot shown to the planner/user defines what element numbers mean.
            nodes = map
            lastScreen = screen
        }
        return screen
    }

    private fun walk(node: AccessibilityNodeInfo, out: MutableList<UiElement>, map: MutableMap<Int, AccessibilityNodeInfo>, insideItem: Boolean, depth: Int) {
        if (out.size >= MAX_ELEMENTS || depth > 40) return
        // Text fields sometimes report "not visible" (e.g. inside Compose interop or behind the
        // keyboard) while still being usable: keep editable ones, skip everything else unseen.
        if (!node.isVisibleToUser && !node.isEditable) return
        val interactive = node.isClickable || node.isLongClickable || node.isEditable || node.isCheckable || node.isScrollable
        val own = ownLabel(node)
        // A pressable row without its own label is named by the text inside it ("Wi-Fi, Connected").
        val label = when {
            own.isNotBlank() -> own
            interactive && !node.isScrollable -> childText(node, 3)
            else -> ""
        }
        val keep = interactive || (label.isNotBlank() && !insideItem)
        if (keep) {
            val id = out.size + 1
            val r = Rect().also { node.getBoundsInScreen(it) }
            out += UiElement(id, role(node), label.take(120), states(node), node.isClickable || node.isLongClickable || node.isCheckable,
                node.isEditable, node.isScrollable, intArrayOf(r.left, r.top, r.right, r.bottom))
            map[id] = node
        }
        val nowInsideItem = insideItem || (interactive && !node.isScrollable && own.isBlank())
        for (i in 0 until node.childCount) {
            val child = node.getChild(i) ?: continue
            walk(child, out, map, nowInsideItem, depth + 1)
        }
    }

    private fun ownLabel(n: AccessibilityNodeInfo): String {
        if (n.isPassword) return n.hintText?.toString()?.takeIf { it.isNotBlank() } ?: "Password"
        val text = n.text?.toString()?.trim().orEmpty()
        val desc = n.contentDescription?.toString()?.trim().orEmpty()
        val hint = n.hintText?.toString()?.trim().orEmpty()
        val shown = if (n.isShowingHintText) "" else text
        return listOf(desc, shown).filter { it.isNotBlank() }.distinct().joinToString(", ").ifBlank { hint }
    }

    private fun childText(n: AccessibilityNodeInfo, max: Int): String {
        val parts = ArrayList<String>()
        fun collect(c: AccessibilityNodeInfo, depth: Int) {
            if (parts.size >= max || depth > 6) return
            if (c.isPassword) return
            val t = (c.contentDescription ?: c.text)?.toString()?.trim().orEmpty()
            if (t.isNotBlank() && t !in parts) parts += t
            for (i in 0 until c.childCount) c.getChild(i)?.let { collect(it, depth + 1) }
        }
        for (i in 0 until n.childCount) n.getChild(i)?.let { collect(it, 1) }
        return parts.joinToString(", ")
    }

    private fun role(n: AccessibilityNodeInfo): String {
        val cls = n.className?.toString().orEmpty()
        val roleDesc = n.extras?.getCharSequence("AccessibilityNodeInfo.roleDescription")?.toString()?.lowercase().orEmpty()
        return when {
            n.isPassword -> "password"
            n.isEditable || cls.endsWith("EditText") -> "field"
            cls.endsWith("Switch") || cls.endsWith("ToggleButton") || roleDesc.contains("switch") -> "switch"
            cls.endsWith("CheckBox") || roleDesc.contains("checkbox") -> "checkbox"
            cls.endsWith("RadioButton") -> "radio"
            cls.endsWith("SeekBar") || roleDesc.contains("slider") -> "slider"
            roleDesc.contains("tab") || cls.endsWith("TabView") -> "tab"
            Build.VERSION.SDK_INT >= Build.VERSION_CODES.P && n.isHeading -> "heading"
            n.isScrollable -> "list"
            cls.endsWith("Button") || cls.endsWith("ImageButton") || roleDesc.contains("button") -> "button"
            n.isClickable && cls.endsWith("ImageView") -> "button"
            n.isClickable && n.childCount > 0 -> "item"
            n.isClickable -> "button"
            cls.endsWith("ImageView") -> "image"
            n.text != null -> "text"
            else -> "other"
        }
    }

    private fun states(n: AccessibilityNodeInfo) = buildList {
        if (n.isCheckable) add(if (n.isChecked) "on" else "off")
        if (n.isSelected) add("selected")
        if (!n.isEnabled) add("disabled")
        if (n.isFocused) add("focused")
        if (n.isEditable && (n.text.isNullOrEmpty() || n.isShowingHintText)) add("empty")
    }

    // ------------------------------------------------------------------ acting

    sealed interface Outcome {
        data object Done : Outcome
        data class Refused(val reason: String) : Outcome
    }

    private fun live(id: Int): AccessibilityNodeInfo? = nodes[id]?.takeIf { it.refresh() }

    suspend fun tap(id: Int, long: Boolean, expectedLabel: String): Outcome {
        val node = live(id) ?: return Outcome.Refused("That item isn't on the screen any more.")
        // Never press something other than what policy approved.
        val approved = lastScreen?.element(id)
        val nowLabel = ownLabel(node).ifBlank { if (node.isClickable && !node.isScrollable) childText(node, 3) else "" }.take(120)
        // The live element AND the numbered snapshot must both still be exactly what policy approved
        // (expectedLabel; an unlabelled element was approved by its role).
        val labelled = nowLabel == expectedLabel && approved?.label == expectedLabel
        val unlabelled = nowLabel.isBlank() && approved != null && approved.label.isBlank() && approved.role == expectedLabel
        if (!labelled && !unlabelled) {
            return Outcome.Refused("The screen changed before I could press that, so I didn't.")
        }
        if (!node.isEnabled) return Outcome.Refused("That item is turned off (disabled) right now.")
        val action = if (long) AccessibilityNodeInfo.ACTION_LONG_CLICK else AccessibilityNodeInfo.ACTION_CLICK
        var target: AccessibilityNodeInfo? = node
        var hops = 0
        while (target != null && hops < 6) {
            val can = if (long) target.isLongClickable else target.isClickable
            if (can && target.performAction(action)) return Outcome.Done
            target = target.parent
            hops++
        }
        // Some apps draw their own controls: touch the middle of the element instead.
        val r = Rect().also { node.getBoundsInScreen(it) }
        if (r.isEmpty) return Outcome.Refused("That item can't be pressed.")
        return if (gesture(r.exactCenterX(), r.exactCenterY(), r.exactCenterX(), r.exactCenterY(), if (long) 700 else 60)) Outcome.Done
        else Outcome.Refused("Android didn't let me press that.")
    }

    fun setText(id: Int, text: String): Pair<Outcome, String?> {
        val node = live(id) ?: return Outcome.Refused("That field isn't on the screen any more.") to null
        if (node.isPassword) return Outcome.Refused("That's a password field. You type passwords yourself; I never do.") to null
        if (!node.isEditable) return Outcome.Refused("That item isn't a text field.") to null
        node.performAction(AccessibilityNodeInfo.ACTION_FOCUS)
        val args = Bundle().apply { putCharSequence(AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE, text) }
        if (!node.performAction(AccessibilityNodeInfo.ACTION_SET_TEXT, args)) return Outcome.Refused("That field didn't accept text.") to null
        node.refresh()
        return Outcome.Done to node.text?.toString()
    }

    suspend fun scroll(direction: String, id: Int?): Outcome {
        val target = id?.let { live(it) } ?: largestScrollable()
        if (target != null) {
            val directional = when (direction) {
                "down" -> AccessibilityAction.ACTION_SCROLL_DOWN
                "up" -> AccessibilityAction.ACTION_SCROLL_UP
                "left" -> AccessibilityAction.ACTION_SCROLL_LEFT
                else -> AccessibilityAction.ACTION_SCROLL_RIGHT
            }
            if (target.actionList.any { it.id == directional.id } && target.performAction(directional.id)) return Outcome.Done
            val generic = if (direction == "down" || direction == "right") AccessibilityNodeInfo.ACTION_SCROLL_FORWARD else AccessibilityNodeInfo.ACTION_SCROLL_BACKWARD
            if (target.performAction(generic)) return Outcome.Done
        }
        // No scrollable element reported: swipe like a finger would, in the middle of the screen.
        val m = service.resources.displayMetrics
        val cx = m.widthPixels / 2f
        val cy = m.heightPixels / 2f
        val dy = m.heightPixels * 0.3f
        val dx = m.widthPixels * 0.3f
        val ok = when (direction) {
            "down" -> gesture(cx, cy + dy, cx, cy - dy, 350)
            "up" -> gesture(cx, cy - dy, cx, cy + dy, 350)
            "left" -> gesture(cx - dx, cy, cx + dx, cy, 300)
            else -> gesture(cx + dx, cy, cx - dx, cy, 300)
        }
        return if (ok) Outcome.Done else Outcome.Refused("I couldn't scroll here.")
    }

    fun pressEnter(): Outcome {
        val focused = service.findFocus(AccessibilityNodeInfo.FOCUS_INPUT) ?: return Outcome.Refused("There's no field selected to press Enter in.")
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R &&
            focused.performAction(AccessibilityAction.ACTION_IME_ENTER.id)
        ) return Outcome.Done
        return Outcome.Refused("This phone doesn't let me press Enter here.")
    }

    private fun largestScrollable(): AccessibilityNodeInfo? = nodes.values.filter { it.isScrollable && it.refresh() }
        .maxByOrNull { Rect().also { r -> it.getBoundsInScreen(r) }.let { r -> r.width() * r.height() } }

    private suspend fun gesture(x1: Float, y1: Float, x2: Float, y2: Float, millis: Long): Boolean {
        val path = Path().apply { moveTo(x1, y1); lineTo(x2, y2) }
        val g = GestureDescription.Builder().addStroke(GestureDescription.StrokeDescription(path, 0, millis)).build()
        return suspendCancellableCoroutine { c ->
            val sent = service.dispatchGesture(g, object : AccessibilityService.GestureResultCallback() {
                override fun onCompleted(gestureDescription: GestureDescription?) { if (c.isActive) c.resume(true) }
                override fun onCancelled(gestureDescription: GestureDescription?) { if (c.isActive) c.resume(false) }
            }, null)
            if (!sent && c.isActive) c.resume(false)
        }
    }

    companion object {
        const val MAX_ELEMENTS = 150
    }
}
