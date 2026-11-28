package app.relay.service

import android.animation.ValueAnimator
import android.content.Context
import android.graphics.Canvas
import android.graphics.Paint
import android.graphics.RectF
import android.view.View

/**
 * Outlines the element Relay is about to press (Normal Mode's "intelligent screen highlighting"):
 * an info-blue rounded outline that springs in and fades in about 0.7 s. Coordinates are the
 * element's screen bounds from the accessibility tree. Never takes touches or focus.
 */
class HighlightView(context: Context) : View(context) {
    private val density = resources.displayMetrics.density
    private val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE
        strokeWidth = 3f * density
        color = 0xFF4C8DFF.toInt() // tokens info
    }
    private val glow = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        style = Paint.Style.STROKE
        strokeWidth = 10f * density
        color = 0x404C8DFF
    }
    private val rect = RectF()
    private var alpha01 = 0f
    private var anim: ValueAnimator? = null

    init {
        importantForAccessibility = IMPORTANT_FOR_ACCESSIBILITY_NO
    }

    fun flash(bounds: IntArray) {
        val loc = IntArray(2).also { getLocationOnScreen(it) }
        val pad = 4f * density
        rect.set(bounds[0] - loc[0] - pad, bounds[1] - loc[1] - pad, bounds[2] - loc[0] + pad, bounds[3] - loc[1] + pad)
        anim?.cancel()
        anim = ValueAnimator.ofFloat(0f, 1f, 1f, 0f).apply {
            duration = 700
            addUpdateListener { alpha01 = it.animatedValue as Float; invalidate() }
            start()
        }
    }

    override fun onDraw(canvas: Canvas) {
        if (alpha01 <= 0.01f || rect.isEmpty) return
        val r = 12f * density
        glow.alpha = (64 * alpha01).toInt()
        paint.alpha = (255 * alpha01).toInt()
        canvas.drawRoundRect(rect, r, r, glow)
        canvas.drawRoundRect(rect, r, r, paint)
    }
}
