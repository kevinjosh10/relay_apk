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
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.Density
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
            val x by host.experience.experience.collectAsState()
            var page by rememberSaveable { mutableStateOf("home") }
            val density = LocalDensity.current
            RelayTheme(highContrast = hc) {
                // Text size in Relay's own screens (Accessibility setting), on top of the system size.
                CompositionLocalProvider(LocalDensity provides Density(density.density, density.fontScale * x.textScale)) {
                    val setup = SetupStatus(
                        microphone = granted(Manifest.permission.RECORD_AUDIO),
                        notifications = Build.VERSION.SDK_INT < 33 || granted(Manifest.permission.POST_NOTIFICATIONS),
                        accessibility = RelayAccessibilityService.isRunning,
                    )
                    val requestMic = { micPermission.launch(Manifest.permission.RECORD_AUDIO) }
                    val requestNotifications = { if (Build.VERSION.SDK_INT >= 33) notificationPermission.launch(Manifest.permission.POST_NOTIFICATIONS) }
                    val openAccessibility = { startActivity(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)) }
                    when {
                        x.mode == null -> OnboardingScreen(host)
                        x.accessibility && page == "home" -> AccessibleHome(
                            host, onSettings = { page = "settings" }, onHistory = { page = "history" },
                            needsSetup = !setup.complete, onSetup = { page = "history" },
                        )
                        else -> MainScreen(
                            host = host, refreshKey = resumes.intValue, setup = setup,
                            onRequestMic = requestMic, onRequestNotifications = requestNotifications, onOpenAccessibility = openAccessibility,
                            initialTab = if (page == "settings") 1 else 0,
                            onBack = if (x.accessibility) ({ page = "home" }) else null,
                        )
                    }
                }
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
