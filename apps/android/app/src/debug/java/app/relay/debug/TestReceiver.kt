package app.relay.debug

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.util.Log
import app.relay.RelayApp

/**
 * Debug builds only (src/debug). The scenario runner sends:
 *   COMMAND   --es text "<what the user would say>"
 *   CONFIGURE --es provider <id> --es model <id> --es url <base> --es key <key> --ez cloud true --ez share true --ez autoyes true
 *   STATE     (logs the host state)
 * Results are read from logcat (tag RelayTest) and from History.
 */
class TestReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val host = (context.applicationContext as RelayApp).host
        when (intent.action) {
            "app.relay.debug.COMMAND" -> intent.getStringExtra("text")?.let { host.submit(it, 1f) }
            "app.relay.debug.CONFIGURE" -> {
                val r = host.settings.reasoning
                val provider = intent.getStringExtra("provider") ?: r.providerId
                val url = intent.getStringExtra("url")
                host.settings.reasoning = r.copy(
                    providerId = provider,
                    model = intent.getStringExtra("model") ?: r.model,
                    customBaseUrl = if (provider == "custom" && url != null) url else r.customBaseUrl,
                    freeUrl = if (provider == "freellmapi" && url != null) url else r.freeUrl,
                    allowCloud = intent.getBooleanExtra("cloud", r.allowCloud),
                )
                intent.getStringExtra("key")?.let { if (provider != null) host.secrets.save(provider, it) }
                if (intent.hasExtra("share")) host.settings.shareScreen = intent.getBooleanExtra("share", false)
                if (intent.hasExtra("autoyes")) host.testAutoAnswer = intent.getBooleanExtra("autoyes", false)
                intent.getStringExtra("mode")?.let { m -> host.experience.update(host.settings.experience.copy(mode = m)) }
                Log.i(TAG, "CONFIGURED provider=$provider model=${host.settings.reasoning.model} ready=${host.reasoning.isConfigured()}")
            }
            "app.relay.debug.STATE" -> Log.i(TAG, "STATE ${host.state.value}")
            "app.relay.debug.SNAPSHOT" -> {
                val snap = app.relay.service.RelayAccessibilityService.access?.snapshot()
                (snap?.describeForModel() ?: "NO SNAPSHOT").lines().forEach { Log.i(TAG, "SNAP $it") }
            }
        }
    }

    companion object {
        const val TAG = "RelayTest"
    }
}
