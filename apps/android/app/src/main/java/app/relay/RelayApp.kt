package app.relay

import android.app.Application

/** Holds the one [RelayHost] for the app process (activity, foreground service and accessibility service share it). */
class RelayApp : Application() {
    val host: RelayHost by lazy { RelayHost(this) }

    override fun onCreate() {
        super.onCreate()
        instance = this
    }

    companion object {
        lateinit var instance: RelayApp
            private set
    }
}
