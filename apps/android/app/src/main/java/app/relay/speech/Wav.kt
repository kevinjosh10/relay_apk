package app.relay.speech

import java.nio.ByteBuffer
import java.nio.ByteOrder

/** PCM WAV helpers shared by capture (upload) and playback (cloud voices). */
object Wav {
    fun fromPcm16(pcm: ByteArray, sampleRate: Int, channels: Int = 1): ByteArray {
        val b = ByteBuffer.allocate(44 + pcm.size).order(ByteOrder.LITTLE_ENDIAN)
        b.put("RIFF".toByteArray()).putInt(36 + pcm.size).put("WAVE".toByteArray())
        b.put("fmt ".toByteArray()).putInt(16).putShort(1).putShort(channels.toShort())
            .putInt(sampleRate).putInt(sampleRate * channels * 2).putShort((channels * 2).toShort()).putShort(16)
        b.put("data".toByteArray()).putInt(pcm.size).put(pcm)
        return b.array()
    }

    fun isWav(b: ByteArray) = b.size > 12 && String(b, 0, 4, Charsets.US_ASCII) == "RIFF" && String(b, 8, 4, Charsets.US_ASCII) == "WAVE"

    /** The PCM payload and its format; null if the clip isn't 16-bit PCM WAV. */
    data class Pcm(val sampleRate: Int, val channels: Int, val data: ByteArray) {
        val durationMillis: Long get() = data.size * 1000L / (sampleRate * channels * 2).coerceAtLeast(1)
    }

    fun parse(wav: ByteArray): Pcm? {
        if (!isWav(wav) || wav.size < 44) return null
        val b = ByteBuffer.wrap(wav).order(ByteOrder.LITTLE_ENDIAN)
        var pos = 12
        var rate = 0
        var channels = 0
        var bits = 0
        while (pos + 8 <= wav.size) {
            val id = String(wav, pos, 4, Charsets.US_ASCII)
            val size = b.getInt(pos + 4).toLong() and 0xFFFFFFFFL
            val body = pos + 8
            if (id == "fmt " && body + 16 <= wav.size) {
                if (b.getShort(body).toInt() != 1) return null // PCM only
                channels = b.getShort(body + 2).toInt()
                rate = b.getInt(body + 4)
                bits = b.getShort(body + 14).toInt()
            } else if (id == "data") {
                if (rate <= 0 || channels <= 0 || bits != 16) return null
                val available = (wav.size - body).toLong()
                // Streamed WAVs may carry a placeholder size (0 or 0xFFFFFFFF): use what is there.
                val len = if (size == 0L || size > available) available else size
                return Pcm(rate, channels, wav.copyOfRange(body, body + len.toInt()))
            }
            if (size > Int.MAX_VALUE - body) return null
            pos = body + size.toInt() + (size and 1).toInt()
        }
        return null
    }
}
