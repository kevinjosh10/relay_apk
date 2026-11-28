package app.relay.speech

import kotlin.math.max
import kotlin.math.sqrt

/**
 * Finds where an utterance starts and ends in 16 kHz mono PCM, so a cloud transcriber receives one
 * clip per thing said (never a continuous stream). Energy-based with an adaptive noise floor:
 * speech starts after [startFrames] loud frames (keeping [preRollFrames] before it, so first
 * syllables aren't cut), and ends after [endFrames] quiet frames or at [maxFrames].
 * Pure logic: fed 20 ms frames, it returns a finished utterance or null.
 */
class Endpointer(
    private val startFrames: Int = 3,      // 60 ms
    private val endFrames: Int = 40,       // 800 ms of quiet ends it
    private val preRollFrames: Int = 15,   // 300 ms kept before the start
    private val minFrames: Int = 20,       // 400 ms: shorter is a click or a breath
    private val maxFrames: Int = 750,      // 15 s cap per utterance
    private val absoluteFloor: Double = 300.0,
) {
    /** Last frame's level 0–1 (for the edge light; real microphone level). */
    var level: Float = 0f
        private set

    private var noise = 400.0
    private val preRoll = ArrayDeque<ShortArray>()
    private val speech = ArrayList<ShortArray>()
    private var loudRun = 0
    private var quietRun = 0
    private var inSpeech = false
    private var rolled = 0

    fun reset() {
        preRoll.clear()
        speech.clear()
        loudRun = 0
        quietRun = 0
        inSpeech = false
        rolled = 0
    }

    /** Feed one 20 ms frame; returns the utterance's PCM (16-bit little-endian) when one has ended. */
    fun feed(frame: ShortArray): ByteArray? {
        val rms = rms(frame)
        level = (rms / 6000.0).coerceIn(0.0, 1.0).toFloat()
        val threshold = max(noise * 3.0, absoluteFloor)
        val loud = rms > threshold

        if (!inSpeech) {
            if (!loud) noise = noise * 0.95 + rms * 0.05 // learn the room only while quiet
            preRoll.addLast(frame)
            if (preRoll.size > preRollFrames + startFrames) preRoll.removeFirst()
            loudRun = if (loud) loudRun + 1 else 0
            if (loudRun >= startFrames) {
                inSpeech = true
                quietRun = 0
                speech.addAll(preRoll)
                rolled = (preRoll.size - startFrames).coerceAtLeast(0)
                preRoll.clear()
            }
            return null
        }

        speech.add(frame)
        quietRun = if (loud) 0 else quietRun + 1
        if (quietRun >= endFrames || speech.size >= maxFrames) {
            val frames = speech.size - quietRun.coerceAtMost(endFrames - 5) // trim most of the trailing silence
            val result = if (speech.size - quietRun - rolled >= minFrames) toBytes(speech.subList(0, frames.coerceAtLeast(1))) else null
            reset()
            return result
        }
        return null
    }

    private fun rms(frame: ShortArray): Double {
        if (frame.isEmpty()) return 0.0
        var sum = 0.0
        for (s in frame) sum += s.toDouble() * s
        return sqrt(sum / frame.size)
    }

    private fun toBytes(frames: List<ShortArray>): ByteArray {
        val out = ByteArray(frames.sumOf { it.size } * 2)
        var i = 0
        for (f in frames) for (s in f) {
            out[i++] = (s.toInt() and 0xFF).toByte()
            out[i++] = ((s.toInt() shr 8) and 0xFF).toByte()
        }
        return out
    }
}
