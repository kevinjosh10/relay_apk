package app.relay.assistant

/** Yes/no answers, read safely: "no" wins when both appear; unclear is treated as no by callers. */
object YesNo {
    private val yes = listOf("yes", "yeah", "yep", "yup", "sure", "ok", "okay", "confirm", "do it", "go ahead", "correct", "right", "that's right")
    private val no = listOf("no", "nope", "cancel", "don't", "do not", "stop", "never mind", "nevermind", "wrong", "not now")

    /** Yes / no with one re-ask. Null means no clear answer. */
    suspend fun ask(question: String, ask: Ask): Boolean? {
        repeat(2) { attempt ->
            val reply = ask(if (attempt == 0) question else "Please say yes or no.") ?: return null
            parse(reply)?.let { return it }
        }
        return null
    }

    fun parse(reply: String): Boolean? {
        // Strip invisible format characters (byte-order marks, zero-width spaces).
        val visible = reply.filter { Character.getType(it) != Character.FORMAT.toInt() }
        val r = visible.trim().trimEnd('.', '!', '?').lowercase()
        if (no.any { r == it || r.startsWith("$it ") || r.startsWith("$it,") }) return false
        if (yes.any { r == it || r.startsWith("$it ") || r.startsWith("$it,") }) return if (r.contains(" no")) null else true
        return null
    }
}
