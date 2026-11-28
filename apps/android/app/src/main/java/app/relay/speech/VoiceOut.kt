package app.relay.speech

import android.content.Context
import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioTrack
import android.os.Bundle
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
import kotlinx.coroutines.CancellableContinuation
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.withContext
import java.util.UUID
import kotlin.coroutines.resume

/**
 * Relay's voice: the phone's text-to-speech (offline voices where installed) and playback of WAV
 * clips from a cloud voice. Everything stops at once with [stopAll] — interruption is first-class.
 */
class VoiceOut(context: Context) {
    private val ready = CompletableDeferred<Boolean>()
    private val tts = TextToSpeech(context.applicationContext) { status -> ready.complete(status == TextToSpeech.SUCCESS) }
    private val pending = HashMap<String, CancellableContinuation<Boolean>>()
    @Volatile private var track: AudioTrack? = null
    @Volatile private var generation = 0

    init {
        tts.setAudioAttributes(attributes)
        tts.setOnUtteranceProgressListener(object : UtteranceProgressListener() {
            override fun onStart(utteranceId: String?) = Unit
            override fun onDone(utteranceId: String?) = finish(utteranceId, true)
            @Deprecated("Deprecated in Java")
            override fun onError(utteranceId: String?) = finish(utteranceId, false)
            override fun onStop(utteranceId: String?, interrupted: Boolean) = finish(utteranceId, false)
        })
    }

    private fun finish(id: String?, done: Boolean) {
        val c = synchronized(pending) { pending.remove(id) } ?: return
        if (c.isActive) c.resume(done)
    }

    suspend fun isReady() = ready.await()

    @Volatile private var attrs: AudioAttributes = attributes

    /**
     * Speech speed, language and where the voice goes. [privateAudio] keeps Relay off the
     * loudspeaker (earpiece / headphones); [accessibilityStream] lets TalkBack's volume and ducking apply.
     */
    fun configure(rate: Float, language: String?, privateAudio: Boolean, accessibilityStream: Boolean) {
        tts.setSpeechRate(rate.coerceIn(0.5f, 2f))
        language?.let { tag -> java.util.Locale.forLanguageTag(tag).takeIf { tts.isLanguageAvailable(it) >= TextToSpeech.LANG_AVAILABLE }?.let { tts.language = it } }
        val usage = when {
            privateAudio -> AudioAttributes.USAGE_VOICE_COMMUNICATION
            accessibilityStream -> AudioAttributes.USAGE_ASSISTANCE_ACCESSIBILITY
            else -> AudioAttributes.USAGE_ASSISTANT
        }
        attrs = AudioAttributes.Builder().setUsage(usage).setContentType(AudioAttributes.CONTENT_TYPE_SPEECH).build()
        tts.setAudioAttributes(attrs)
    }

    /** Speaks with the phone's voice; true when finished, false when interrupted or unavailable. */
    suspend fun speak(text: String): Boolean {
        if (text.isBlank()) return true
        if (!ready.await()) return false
        stopAll()
        val id = UUID.randomUUID().toString()
        return suspendCancellableCoroutine { c ->
            synchronized(pending) { pending[id] = c }
            c.invokeOnCancellation { tts.stop() }
            tts.speak(text, TextToSpeech.QUEUE_FLUSH, Bundle(), id)
        }
    }

    /** Plays PCM WAV clips in order; true when finished, false when interrupted. Throws if a clip isn't playable. */
    suspend fun play(clips: List<ByteArray>): Boolean {
        stopAll()
        val mine = generation
        for (clip in clips) {
            val pcm = Wav.parse(clip) ?: throw IllegalArgumentException("The voice sent audio that isn't PCM WAV.")
            val t = withContext(Dispatchers.IO) {
                AudioTrack.Builder()
                    .setAudioAttributes(attrs)
                    .setAudioFormat(
                        AudioFormat.Builder().setSampleRate(pcm.sampleRate).setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                            .setChannelMask(if (pcm.channels == 2) AudioFormat.CHANNEL_OUT_STEREO else AudioFormat.CHANNEL_OUT_MONO).build(),
                    )
                    .setTransferMode(AudioTrack.MODE_STATIC)
                    .setBufferSizeInBytes(pcm.data.size.coerceAtLeast(1024))
                    .build().also { it.write(pcm.data, 0, pcm.data.size) }
            }
            if (mine != generation) {
                t.release()
                return false
            }
            track = t
            t.play()
            try {
                var waited = 0L
                while (waited < pcm.durationMillis + 80 && mine == generation) {
                    delay(40)
                    waited += 40
                }
            } finally {
                runCatching { t.stop() }
                t.release()
                if (track === t) track = null
            }
            if (mine != generation) return false
        }
        return true
    }

    /** Renders [text] with the phone's voice to a WAV file (for the speech-to-text test); null if the engine can't. */
    suspend fun render(text: String, dir: java.io.File): ByteArray? {
        if (!ready.await()) return null
        val file = java.io.File.createTempFile("relay-test", ".wav", dir)
        val id = UUID.randomUUID().toString()
        val ok = suspendCancellableCoroutine { c ->
            synchronized(pending) { pending[id] = c }
            if (tts.synthesizeToFile(text, Bundle(), file, id) != TextToSpeech.SUCCESS) finish(id, false)
        }
        return try {
            if (ok) file.readBytes().takeIf { Wav.parse(it) != null } else null
        } finally {
            file.delete()
        }
    }

    fun stopAll() {
        generation++
        runCatching { track?.stop() }
        tts.stop()
        val all = synchronized(pending) { pending.values.toList().also { pending.clear() } }
        all.forEach { if (it.isActive) it.resume(false) }
    }

    fun shutdown() {
        stopAll()
        tts.shutdown()
    }

    companion object {
        private val attributes = AudioAttributes.Builder()
            .setUsage(AudioAttributes.USAGE_ASSISTANT)
            .setContentType(AudioAttributes.CONTENT_TYPE_SPEECH)
            .build()
    }
}
