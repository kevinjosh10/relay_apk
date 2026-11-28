package app.relay.data

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/**
 * API keys, encrypted with an AES-GCM key that never leaves the Android Keystore (hardware-backed
 * where the phone has it). Only ciphertext is written to app-private storage; it is excluded from
 * backups. Keys are never logged, shown in full, or put in prompts.
 */
class Secrets(context: Context) {
    private val prefs = context.getSharedPreferences("relay.secrets", Context.MODE_PRIVATE)

    fun save(providerId: String, secret: String) {
        require(validId(providerId)) { "bad provider id" }
        val cipher = Cipher.getInstance(TRANSFORM)
        cipher.init(Cipher.ENCRYPT_MODE, key())
        val sealed = cipher.iv + cipher.doFinal(secret.trim().toByteArray(Charsets.UTF_8))
        prefs.edit().putString(providerId, Base64.encodeToString(sealed, Base64.NO_WRAP)).apply()
    }

    fun read(providerId: String): String? {
        if (!validId(providerId)) return null
        val stored = prefs.getString(providerId, null) ?: return null
        return try {
            val sealed = Base64.decode(stored, Base64.NO_WRAP)
            val cipher = Cipher.getInstance(TRANSFORM)
            cipher.init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(128, sealed, 0, IV_BYTES))
            String(cipher.doFinal(sealed, IV_BYTES, sealed.size - IV_BYTES), Charsets.UTF_8)
        } catch (e: Exception) {
            null // key invalidated (e.g. device restore): the user re-enters it
        }
    }

    fun exists(providerId: String): Boolean = prefs.contains(providerId)

    fun delete(providerId: String): Boolean {
        val had = prefs.contains(providerId)
        prefs.edit().remove(providerId).apply()
        return had
    }

    private fun key(): SecretKey {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        (ks.getKey(ALIAS, null) as? SecretKey)?.let { return it }
        val gen = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        gen.init(
            KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build(),
        )
        return gen.generateKey()
    }

    companion object {
        private const val ALIAS = "relay.secrets.v1"
        private const val TRANSFORM = "AES/GCM/NoPadding"
        private const val IV_BYTES = 12

        fun validId(id: String) = id.matches(Regex("[a-z0-9-]{1,32}"))

        /** Last four characters only, for "saved" labels. */
        fun mask(secret: String) = if (secret.length <= 4) "••••" else "••••" + secret.takeLast(4)
    }
}
