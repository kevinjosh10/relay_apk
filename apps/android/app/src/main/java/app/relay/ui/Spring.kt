package app.relay.ui

import android.animation.TimeInterpolator
import kotlin.math.cos
import kotlin.math.exp
import kotlin.math.ln
import kotlin.math.sin
import kotlin.math.sqrt

/**
 * A damped spring (mass 1) as an interpolator, from the motion tokens (dampingRatio 0.86,
 * stiffness 246.7: quick, a hint of overshoot, no wobble). [durationMillis] is how long it takes
 * to settle within 0.1 %, so a ValueAnimator using it ends exactly when the spring is at rest.
 */
class Spring(private val dampingRatio: Float = 0.86f, private val stiffness: Float = 246.7f) : TimeInterpolator {
    private val omega = sqrt(stiffness.toDouble())
    private val zeta = dampingRatio.toDouble()

    val durationMillis: Long = (ln(1000.0) / (zeta * omega) * 1000).toLong()

    /** Position at time [seconds] from 0 (start) to 1 (rest), possibly overshooting slightly. */
    fun position(seconds: Double): Double = if (zeta < 1) {
        val wd = omega * sqrt(1 - zeta * zeta)
        1 - exp(-zeta * omega * seconds) * (cos(wd * seconds) + (zeta * omega / wd) * sin(wd * seconds))
    } else {
        1 - exp(-omega * seconds) * (1 + omega * seconds)
    }

    override fun getInterpolation(input: Float): Float =
        if (input >= 1f) 1f else position(input * durationMillis / 1000.0).toFloat()
}
