package app.relay.speech

import android.annotation.SuppressLint
import android.media.AudioFormat
import android.media.AudioRecord
import android.media.MediaRecorder

/**
 * Microphone capture for cloud transcription: 16 kHz mono PCM in 20 ms frames through [Endpointer],
 * so only whole utterances leave the phone (as WAV). Nothing is kept while [paused] (Relay is
 * speaking) and nothing is captured at all unless the user turned listening on.
 */
class MicCapture(
    private val onUtterance: (ByteArray) -> Unit,
    private val onLevel: (Float) -> Unit,
) {
    @Volatile var paused = false
    @Volatile private var running = false
    private var thread: Thread? = null

    /** Caller must hold RECORD_AUDIO (checked by the service before starting). */
    @SuppressLint("MissingPermission")
    fun start(): Boolean {
        if (running) return true
        val minBuf = AudioRecord.getMinBufferSize(RATE, AudioFormat.CHANNEL_IN_MONO, AudioFormat.ENCODING_PCM_16BIT)
        if (minBuf <= 0) return false
        val record = AudioRecord(MediaRecorder.AudioSource.VOICE_RECOGNITION, RATE, AudioFormat.CHANNEL_IN_MONO,
            AudioFormat.ENCODING_PCM_16BIT, maxOf(minBuf, FRAME * 2 * 10))
        if (record.state != AudioRecord.STATE_INITIALIZED) {
            record.release()
            return false
        }
        running = true
        thread = Thread({
            val endpointer = Endpointer()
            val frame = ShortArray(FRAME)
            record.startRecording()
            try {
                while (running) {
                    val n = record.read(frame, 0, FRAME)
                    if (n <= 0) continue
                    if (paused) {
                        endpointer.reset()
                        onLevel(0f)
                        continue
                    }
                    val pcm = endpointer.feed(if (n == FRAME) frame.copyOf() else frame.copyOf(n))
                    onLevel(endpointer.level)
                    if (pcm != null) onUtterance(Wav.fromPcm16(pcm, RATE))
                }
            } finally {
                record.stop()
                record.release()
            }
        }, "relay-mic").apply { start() }
        return true
    }

    fun stop() {
        running = false
        thread?.join(500)
        thread = null
    }

    companion object {
        const val RATE = 16_000
        const val FRAME = 320 // 20 ms
    }
}
