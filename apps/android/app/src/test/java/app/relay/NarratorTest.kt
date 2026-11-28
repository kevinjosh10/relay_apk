package app.relay

import app.relay.assistant.Narration
import app.relay.assistant.Narrator
import app.relay.assistant.down
import app.relay.assistant.up
import app.relay.exec.Screen
import app.relay.exec.UiElement
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class NarratorTest {
    private fun el(id: Int, role: String, label: String, states: List<String> = emptyList(), clickable: Boolean = role == "button") =
        UiElement(id, role, label, states, clickable, role == "field", false)

    private val settings = Screen("Settings", "com.android.settings", "", listOf(
        el(1, "heading", "Settings"), el(2, "item", "Network & internet", clickable = true), el(3, "switch", "Wi-Fi", listOf("on"), clickable = true),
        el(4, "item", "Display", clickable = true), el(5, "item", "Battery", clickable = true), el(6, "item", "Sound", clickable = true),
    ))

    @Test fun delta_says_where_you_are_after_switching_apps() {
        val home = Screen("Pixel Launcher", "com.google.android.apps.nexuslauncher", "", listOf(el(1, "item", "Messages", clickable = true)))
        assertEquals("Now in Settings.", Narrator.delta(home, settings, Narration.Essential))
    }

    @Test fun delta_reports_switch_changes_and_stays_quiet_when_nothing_changed() {
        val off = settings.copy(elements = settings.elements.map { if (it.label == "Wi-Fi") it.copy(states = listOf("off")) else it })
        assertTrue(Narrator.delta(settings, off, Narration.Balanced)!!.contains("Wi-Fi is now off"))
        assertNull(Narrator.delta(settings, settings, Narration.Balanced))
    }

    @Test fun permission_dialogs_are_announced_with_their_choices() {
        val dialog = Screen("Camera", "com.android.camera2", "", listOf(
            el(1, "text", "Allow Camera to access this device's location?"),
            el(2, "button", "While using the app"), el(3, "button", "Only this time"), el(4, "button", "Don't allow"),
        ))
        val said = Narrator.delta(settings, dialog, Narration.Essential)!!
        assertTrue(said, said.contains("Allow Camera to access") && said.contains("Choices: While using the app, Only this time, Don't allow"))
    }

    @Test fun levels_say_progressively_more() {
        val essential = Narrator.describe(settings, Narration.Essential)
        val balanced = Narrator.describe(settings, Narration.Balanced)
        val complete = Narrator.describe(settings, Narration.Complete)
        assertTrue(essential.length < balanced.length && balanced.length < complete.length)
        assertFalse(essential.contains("Battery"))
        assertTrue(complete.contains("6, Sound"))
        assertEquals("Wi-Fi, switch, on", Narrator.spoken(settings.elements[2]))
    }

    @Test fun narration_level_steps_stop_at_the_ends() {
        assertEquals(Narration.Complete, Narration.Complete.up())
        assertEquals(Narration.Essential, Narration.Essential.down())
        assertEquals(Narration.Detailed, Narration.Balanced.up())
    }
}
