package app.relay.ui

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.core.content.ContextCompat
import app.relay.RelayApp
import app.relay.service.RelayAccessibilityService

/** The only screen: History (default) and API setup, plus the setup checklist until Relay is ready. */
class MainActivity : ComponentActivity() {
    private val resumes = mutableIntStateOf(0)

    private val micPermission = registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
        resumes.intValue++
        if (granted) (application as RelayApp).host.clearProblem()
    }
    private val notificationPermission = registerForActivityResult(ActivityResultContracts.RequestPermission()) { resumes.intValue++ }

    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        val host = (application as RelayApp).host
        setContent {
            val hc by host.highContrast.collectAsState()
            RelayTheme(highContrast = hc) {
                MainScreen(
                    host = host,
                    refreshKey = resumes.intValue,
                    setup = SetupStatus(
                        microphone = granted(Manifest.permission.RECORD_AUDIO),
                        notifications = Build.VERSION.SDK_INT < 33 || granted(Manifest.permission.POST_NOTIFICATIONS),
                        accessibility = RelayAccessibilityService.isRunning,
                    ),
                    onRequestMic = { micPermission.launch(Manifest.permission.RECORD_AUDIO) },
                    onRequestNotifications = { if (Build.VERSION.SDK_INT >= 33) notificationPermission.launch(Manifest.permission.POST_NOTIFICATIONS) },
                    onOpenAccessibility = { startActivity(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)) },
                )
            }
        }
    }

    override fun onResume() {
        super.onResume()
        resumes.intValue++ // re-check permissions and the accessibility service after Settings
    }

    private fun granted(p: String) = ContextCompat.checkSelfPermission(this, p) == PackageManager.PERMISSION_GRANTED
}

data class SetupStatus(val microphone: Boolean, val notifications: Boolean, val accessibility: Boolean) {
    val complete get() = microphone && notifications && accessibility
}
