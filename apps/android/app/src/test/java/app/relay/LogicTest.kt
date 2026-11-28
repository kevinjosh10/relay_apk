package app.relay

import app.relay.assistant.YesNo
import app.relay.net.EndpointPolicy
import app.relay.providers.ModelPlanner
import app.relay.service.VolumeChord
import app.relay.service.VolumeChord.Decision
import app.relay.speech.CloudSpeech
import app.relay.speech.Endpointer
import app.relay.speech.Wav
import app.relay.ui.Spring
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.math.PI
import kotlin.math.sin

class YesNoTest {
    @Test fun answers_are_read_safely() {
        assertEquals(true, YesNo.parse("Yes."))
        assertEquals(true, YesNo.parse("okay do it"))
        assertEquals(false, YesNo.parse("no"))
        assertEquals(false, YesNo.parse("don't"))
        assertEquals(null, YesNo.parse("yes no"))       // conflicting: unclear
        assertEquals(null, YesNo.parse("maybe"))
        assertEquals(true, YesNo.parse("﻿yes"))      // invisible BOM stripped
    }
}

class VolumeChordTest {
    @Test fun both_keys_within_the_window_toggle_once_and_swallow_everything() {
        val c = VolumeChord(150)
        assertEquals(Decision.Consume, c.onKey(isVolumeUp = true, isDown = true, repeatCount = 0, timeMs = 1000))
        assertEquals(Decision.Toggle, c.onKey(isVolumeUp = false, isDown = true, repeatCount = 0, timeMs = 1060))
        assertEquals(Decision.Consume, c.onKey(true, true, 1, 1500))   // held: still part of the chord
        assertEquals(Decision.Consume, c.onKey(true, false, 0, 1600))
        assertEquals(Decision.Consume, c.onKey(false, false, 0, 1610))
    }

    @Test fun a_lone_press_still_changes_the_volume() {
        val c = VolumeChord(150)
        assertEquals(Decision.Consume, c.onKey(true, true, 0, 0))
        assertEquals(Decision.Adjust(up = true), c.onKey(true, false, 0, 90))
        assertEquals(Decision.Consume, c.onKey(false, true, 0, 1000))
        assertEquals(Decision.Adjust(up = false), c.onKey(false, false, 0, 1100))
    }

    @Test fun a_held_key_repeats_like_a_volume_key_and_does_not_double_step_on_release() {
        val c = VolumeChord(150)
        c.onKey(false, true, 0, 0)
        assertEquals(Decision.Adjust(up = false), c.onKey(false, true, 1, 500))
        assertEquals(Decision.Adjust(up = false), c.onKey(false, true, 2, 550))
        assertEquals(Decision.Consume, c.onKey(false, false, 0, 600))
    }

    @Test fun keys_pressed_far_apart_are_not_a_chord() {
        val c = VolumeChord(150)
        c.onKey(true, true, 0, 0)
        assertEquals(Decision.Consume, c.onKey(false, true, 0, 400))
    }
}

class EndpointerTest {
    private fun tone(frames: Int, amp: Double) = List(frames) { f -> ShortArray(320) { i -> (amp * sin(2 * PI * 220 * (f * 320 + i) / 16000)).toInt().toShort() } }
    private fun silence(frames: Int) = List(frames) { ShortArray(320) }

    @Test fun one_utterance_is_cut_out_of_silence_with_pre_roll() {
        val e = Endpointer()
        var out: ByteArray? = null
        (silence(50) + tone(60, 8000.0) + silence(45)).forEach { f -> e.feed(f)?.let { out = it } }
        val pcm = assertNotNull(out).let { out!! }
        val ms = pcm.size / 2 / 16
        assertTrue("got $ms ms", ms in 1200..2400) // 1.2 s of speech + pre-roll + a little tail
    }

    @Test fun clicks_and_breaths_are_ignored() {
        val e = Endpointer()
        var out: ByteArray? = null
        (silence(50) + tone(5, 8000.0) + silence(60)).forEach { f -> e.feed(f)?.let { out = it } }
        assertNull(out)
    }
}

class WavTest {
    @Test fun round_trip_and_streamed_placeholder_sizes() {
        val wav = Wav.fromPcm16(ByteArray(32000), 16000)
        assertTrue(Wav.isWav(wav))
        assertEquals(1000L, Wav.parse(wav)!!.durationMillis)
        val streamed = wav.copyOf().also { java.nio.ByteBuffer.wrap(it).order(java.nio.ByteOrder.LITTLE_ENDIAN).putInt(40, -1) }
        assertEquals(1000L, Wav.parse(streamed)!!.durationMillis)
        assertNull(Wav.parse("not audio at all, just some text here.......".toByteArray()))
    }
}

class EndpointPolicyTest {
    @Test fun https_or_this_phone_and_nothing_without_cloud_consent() {
        assertTrue(EndpointPolicy.resolve("https://api.sarvam.ai", allowCloud = true) is EndpointPolicy.Result.Ok)
        assertTrue(EndpointPolicy.resolve("https://api.sarvam.ai", allowCloud = false) is EndpointPolicy.Result.Refused)
        assertTrue(EndpointPolicy.resolve("http://example.com", allowCloud = true) is EndpointPolicy.Result.Refused)
        assertTrue(EndpointPolicy.resolve("http://127.0.0.1:31415/v1", allowCloud = false) is EndpointPolicy.Result.Ok)
        assertTrue(EndpointPolicy.resolve("http://localhost:8080", allowCloud = false) is EndpointPolicy.Result.Ok)
        assertTrue(EndpointPolicy.resolve("ftp://x", allowCloud = true) is EndpointPolicy.Result.Refused)
        assertFalse(EndpointPolicy.isLoopback("cafe.de"))   // never resolved: a name is not a literal
        assertTrue(EndpointPolicy.isLoopback("[::1]"))
    }
}

class PlannerJsonTest {
    @Test fun json_is_found_inside_fences_and_prose() {
        assertEquals("actions", ModelPlanner.extractJson("Sure!\n```json\n{\"type\":\"actions\",\"actions\":[]}\n```")!!.getString("type"))
        assertNull(ModelPlanner.extractJson("no json here"))
        assertNull(ModelPlanner.extractJson("{broken"))
    }
}

class ChunkAndSpringTest {
    @Test fun long_text_splits_at_sentence_ends() {
        val text = List(300) { "This is one sentence." }.joinToString(" ")
        val parts = CloudSpeech.chunk(text, 2500)
        assertTrue(parts.size > 1)
        assertTrue(parts.all { it.length <= 2500 && it.endsWith(".") })
    }

    @Test fun spring_starts_at_zero_and_settles_at_one() {
        val s = Spring()
        assertEquals(0f, s.getInterpolation(0f), 1e-4f)
        assertEquals(1f, s.getInterpolation(1f), 1e-4f)
        assertTrue(s.durationMillis in 300..900)
        assertTrue((0..100).map { s.getInterpolation(it / 100f) }.maxOrNull()!! < 1.05f) // a hint of overshoot, no wobble
    }
}
