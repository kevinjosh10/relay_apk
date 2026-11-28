package app.relay.service

/**
 * Detects volume-up + volume-down pressed together (owner's phone shortcut for always-on listening)
 * without breaking normal volume keys. Accessibility services can't re-send a key they swallowed,
 * so a lone volume press is held briefly; if its partner doesn't arrive within [windowMs] the
 * press is replayed as a normal volume step (and repeated while held). Pure logic, unit-tested.
 */
class VolumeChord(private val windowMs: Long = 150) {

    sealed interface Decision {
        /** Swallow the event; nothing else to do. */
        data object Consume : Decision
        /** Swallow and toggle listening (the chord). */
        data object Toggle : Decision
        /** Swallow and perform one normal volume step ourselves. */
        data class Adjust(val up: Boolean) : Decision
    }

    private class Key {
        var down = false
        var downAt = 0L
        var adjusted = false
    }

    private val up = Key()
    private val dn = Key()
    private var chord = false

    fun onKey(isVolumeUp: Boolean, isDown: Boolean, repeatCount: Int, timeMs: Long): Decision {
        val me = if (isVolumeUp) up else dn
        val other = if (isVolumeUp) dn else up
        if (isDown) {
            if (repeatCount == 0) {
                me.down = true
                me.downAt = timeMs
                me.adjusted = false
                if (!chord && other.down && !other.adjusted && timeMs - other.downAt <= windowMs) {
                    chord = true
                    return Decision.Toggle
                }
                return Decision.Consume
            }
            // Held: once the window has passed without a partner, behave like a held volume key.
            if (!chord && timeMs - me.downAt > windowMs) {
                me.adjusted = true
                return Decision.Adjust(isVolumeUp)
            }
            return Decision.Consume
        }
        // Key up.
        val wasDown = me.down
        me.down = false
        if (chord) {
            if (!up.down && !dn.down) chord = false
            return Decision.Consume
        }
        if (wasDown && !me.adjusted) {
            me.adjusted = true
            return Decision.Adjust(isVolumeUp)
        }
        return Decision.Consume
    }
}
