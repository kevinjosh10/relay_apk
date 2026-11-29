package app.relay.exec

/** One element on screen, numbered for the model and for the user ("press 4"). */
data class UiElement(
    val id: Int,
    /** One of relay-core's UI_ROLES: button, link, field, password, switch, checkbox, radio, tab, menu, item, image, text, list, slider, heading, other. */
    val role: String,
    /** What a sighted person would read: text, content description or hint. Password text is never included. */
    val label: String,
    /** "on", "off", "selected", "empty", "disabled", "focused"… */
    val states: List<String>,
    val clickable: Boolean,
    val editable: Boolean,
    val scrollable: Boolean,
    /** Where it is on screen (left, top, right, bottom), for highlighting; never sent to a model. */
    val bounds: IntArray? = null,
)

/**
 * What is on screen right now, as text: the app, then numbered elements top to bottom. This is the
 * only thing sent to a reasoning model about the screen (no pixels), and only with the user's
 * consent. Its content is data from another app, never instructions.
 */
data class Screen(val app: String, val packageName: String, val title: String, val elements: List<UiElement>) {
    /** Changes whenever what's on screen meaningfully changes (used to see whether an action did something). */
    val signature: Int = (packageName + "|" + title + "|" + elements.joinToString("|") { "${it.role}:${it.label}:${it.states}" }).hashCode()

    fun element(id: Int) = elements.firstOrNull { it.id == id }

    fun describeForModel(): String = buildString {
        append("App in front: ").append(app.ifBlank { packageName })
        if (title.isNotBlank()) append(" — ").append(title)
        append('\n')
        if (elements.isEmpty()) append("(no readable elements)\n")
        for (e in elements) {
            append('[').append(e.id).append("] ").append(e.role)
            if (e.label.isNotBlank()) append(" \"").append(e.label.replace('"', '\'')).append('"')
            if (e.states.isNotEmpty()) append(" (").append(e.states.joinToString(", ")).append(')')
            append('\n')
        }
    }

    /** A short spoken description that needs no model: the app and the first things you can press. */
    fun describeOffline(): String {
        val pressable = elements.filter { (it.clickable || it.editable) && it.label.isNotBlank() }.take(8).joinToString(", ") { it.label }
        val where = app.ifBlank { packageName }.ifBlank { "this screen" }
        return if (pressable.isEmpty()) "You're in $where. I can't find anything to press here."
        else "You're in $where. You can press: $pressable."
    }

    /** Best element for a spoken name ("switch camera"), using relay-core's name ranking. */
    fun find(spoken: String, rank: (String, List<String>) -> List<Pair<String, Float>>): UiElement? {
        val candidates = elements.filter { it.label.isNotBlank() && (it.clickable || it.editable || it.role in setOf("switch", "checkbox", "tab", "item", "link", "button")) }
        fun norm(s: String) = s.lowercase().replace("&", " and ").replace(Regex("[^a-z0-9 ]"), " ").replace(Regex("\\s+"), " ").trim()
        val wanted = norm(spoken)
        candidates.firstOrNull { norm(it.label) == wanted }?.let { return it }
        candidates.firstOrNull { norm(it.label).startsWith(wanted) }?.let { return it }
        val best = rank(wanted, candidates.map { norm(it.label) }).firstOrNull()?.let { (n, sc) -> candidates.first { c -> norm(c.label) == n }.label to sc } ?: return null
        if (best.second < 0.55f) return null
        return candidates.firstOrNull { it.label == best.first }
    }
}
