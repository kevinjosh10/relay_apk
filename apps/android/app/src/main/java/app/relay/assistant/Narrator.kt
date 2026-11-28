package app.relay.assistant

import app.relay.exec.Screen
import app.relay.exec.UiElement

/** How much Relay says about a screen (Accessibility Mode setting; Addendum E). */
enum class Narration { Essential, Balanced, Detailed, Complete }

/**
 * Turns screens into speech for people who can't see them. Meaningful first, never a blind
 * top-to-bottom read: what changed (Delta), where you are, what needs attention (a dialog), then
 * the most useful things you can do — as much as the chosen narration level asks for.
 */
object Narrator {

    /** What changed between two screens, said briefly; null when nothing meaningful changed. */
    fun delta(before: Screen?, after: Screen?, level: Narration): String? {
        if (after == null) return null
        val parts = mutableListOf<String>()
        val appChanged = before == null || before.packageName != after.packageName
        if (appChanged) parts += "Now in ${after.app.ifBlank { "another app" }}."
        else if (before?.title != after.title && after.title.isNotBlank()) parts += "${after.title}."
        dialog(after)?.let { parts += it }
        if (level >= Narration.Balanced) {
            val appeared = after.elements.filter { e -> e.label.isNotBlank() && before?.elements?.none { it.label == e.label } != false }
            val news = appeared.filter { it.role in IMPORTANT_ROLES }.take(if (level == Narration.Balanced) 3 else 6)
            if (!appChanged && news.isNotEmpty()) parts += "New: " + news.joinToString(", ") { spoken(it, level) } + "."
            changedStates(before, after).takeIf { it.isNotEmpty() }?.let { parts += it.joinToString(" ") }
        }
        return parts.joinToString(" ").ifBlank { null }
    }

    /** A screen described at [level]: heading and any dialog first, then what can be done. */
    fun describe(s: Screen, level: Narration): String {
        val parts = mutableListOf("${s.app.ifBlank { "This screen" }}${if (s.title.isNotBlank()) ", ${s.title}" else ""}.")
        dialog(s)?.let { parts += it }
        s.elements.firstOrNull { it.role == "heading" }?.let { if (it.label != s.title) parts += "${it.label}." }
        val actionable = s.elements.filter { it.label.isNotBlank() && (it.clickable || it.editable) }
        when (level) {
            Narration.Essential -> if (actionable.isNotEmpty()) parts += "${actionable.size} things to press. Say “more detail” to hear them."
            Narration.Balanced -> if (actionable.isNotEmpty()) parts += "You can: " + actionable.take(4).joinToString(", ") { it.label } + "."
            Narration.Detailed -> if (actionable.isNotEmpty()) parts += actionable.take(10).joinToString(". ") { spoken(it, level) } + "."
            Narration.Complete -> parts += s.elements.filter { it.label.isNotBlank() }
                .joinToString(". ") { "${it.id}, ${spoken(it, level)}" } + "."
        }
        return parts.joinToString(" ")
    }

    /** One element as heard while exploring ("Send SMS, button" / "Wi-Fi, switch, on"). */
    fun spoken(e: UiElement, level: Narration = Narration.Detailed): String {
        val role = when (e.role) {
            "item" -> ""
            "text", "other" -> ""
            "field" -> if ("empty" in e.states) "text field, empty" else "text field"
            else -> e.role
        }
        val states = e.states.filter { it in setOf("on", "off", "selected", "disabled") }
        return listOf(e.label, role, states.joinToString(" ")).filter { it.isNotBlank() }
            .joinToString(", ").let { if (level == Narration.Essential) e.label else it }
    }

    /** A dialog or permission prompt is the most important thing on screen: say its question and choices. */
    private fun dialog(s: Screen): String? {
        val buttons = s.elements.filter { it.role == "button" && it.label.length <= 24 }.map { it.label }
        val dialogWords = listOf("allow", "don’t allow", "don't allow", "while using the app", "only this time", "cancel", "ok", "wait", "close app", "deny")
        val choices = buttons.filter { b -> dialogWords.any { b.equals(it, ignoreCase = true) } }
        if (choices.size < 2) return null
        val question = s.elements.firstOrNull { it.role in setOf("text", "heading") && it.label.endsWith("?") }?.label
        return listOfNotNull(question, "Choices: ${choices.joinToString(", ")}.").joinToString(" ")
    }

    private fun changedStates(before: Screen?, after: Screen): List<String> {
        if (before == null || before.packageName != after.packageName) return emptyList()
        return after.elements.mapNotNull { e ->
            val old = before.elements.firstOrNull { it.label == e.label && it.role == e.role } ?: return@mapNotNull null
            val now = e.states.firstOrNull { it == "on" || it == "off" }
            val was = old.states.firstOrNull { it == "on" || it == "off" }
            if (now != null && was != null && now != was) "${e.label} is now $now." else null
        }.take(3)
    }

    private val IMPORTANT_ROLES = setOf("button", "field", "switch", "checkbox", "tab", "heading", "link", "item")
}
