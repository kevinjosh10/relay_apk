package app.relay.service

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import app.relay.R
import app.relay.RelayApp
import app.relay.ui.MainActivity

/**
 * The visible foreground service that holds the microphone while always-on listening is on
 * (Android requires one; its notification has a Stop button). Starting it is the only way
 * listening begins; stopping listening stops it.
 */
class RelayService : Service() {

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val host = (application as RelayApp).host
        if (intent?.action == ACTION_STOP) {
            host.stopListening()
            return START_NOT_STICKY
        }
        try {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                startForeground(NOTIFICATION_ID, notification(), ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE)
            } else {
                startForeground(NOTIFICATION_ID, notification())
            }
        } catch (e: RuntimeException) {
            // Android 12+ can refuse microphone services started while Relay isn't in front
            // (ForegroundServiceStartNotAllowedException / SecurityException). Say so; never listen hidden.
            host.stopListening("Android didn't allow listening to start from the background. Open Relay once, then try again.")
            stopSelf()
            return START_NOT_STICKY
        }
        host.beginCapture()
        // Not sticky: if the system kills Relay, listening stays off until the user turns it on again.
        return START_NOT_STICKY
    }

    private fun notification(): Notification {
        val nm = getSystemService(NotificationManager::class.java)
        if (nm.getNotificationChannel(CHANNEL) == null) {
            nm.createNotificationChannel(NotificationChannel(CHANNEL, getString(R.string.channel_listening), NotificationManager.IMPORTANCE_LOW).apply {
                setShowBadge(false)
            })
        }
        val open = PendingIntent.getActivity(this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val stop = PendingIntent.getService(this, 1, Intent(this, RelayService::class.java).setAction(ACTION_STOP), PendingIntent.FLAG_IMMUTABLE)
        return Notification.Builder(this, CHANNEL)
            .setSmallIcon(R.drawable.ic_stat_relay)
            .setContentTitle(getString(R.string.notification_listening))
            .setContentText(getString(R.string.notification_listening_text))
            .setContentIntent(open)
            .setOngoing(true)
            .addAction(Notification.Action.Builder(null, getString(R.string.action_stop), stop).build())
            .build()
    }

    companion object {
        private const val CHANNEL = "listening"
        private const val NOTIFICATION_ID = 1
        const val ACTION_STOP = "app.relay.STOP_LISTENING"
    }
}
