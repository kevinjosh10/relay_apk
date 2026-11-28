package app.relay.exec

import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager

data class InstalledApp(val name: String, val packageName: String)

/** Launchable apps by their visible names (no QUERY_ALL_PACKAGES: only what the launcher shows). */
class AppCatalog(private val context: Context) {
    @Volatile var apps: List<InstalledApp> = emptyList()
        private set

    fun refresh() {
        val pm = context.packageManager
        val intent = Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER)
        val found = if (android.os.Build.VERSION.SDK_INT >= 33) {
            pm.queryIntentActivities(intent, PackageManager.ResolveInfoFlags.of(0))
        } else {
            @Suppress("DEPRECATION") pm.queryIntentActivities(intent, 0)
        }
        apps = found.map { InstalledApp(it.loadLabel(pm).toString().trim(), it.activityInfo.packageName) }
            .filter { it.name.isNotEmpty() && it.packageName != context.packageName }
            .distinctBy { it.packageName }
            .sortedBy { it.name.lowercase() }
    }

    fun byName(name: String) = apps.firstOrNull { it.name.equals(name, ignoreCase = true) }

    fun byPackage(pkg: String?) = apps.firstOrNull { it.packageName == pkg }
}
