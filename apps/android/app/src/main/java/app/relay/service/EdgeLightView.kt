package app.relay.service

import android.animation.ValueAnimator
import android.content.Context
import android.graphics.Canvas
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.SweepGradient
import android.os.Build
import android.view.RoundedCorner
import android.view.View
import android.view.animation.LinearInterpolator
import app.relay.ui.Spring

/**
 * The edge light shown while Relay is on: a glow hugging the screen's rounded corners in the
 * owner's colours (orange, pink, violet, cyan; design tokens edgeLight), slowly turning, and
 * brightening with the real microphone level. Drawn with stacked strokes instead of a blur so it
 * stays on the GPU. Never takes touches or focus.
 */
class EdgeLightView(context: Context) : View(context) {
    private val density = resources.displayMetrics.density
    private val core = 3f * density   // tokens Component.edgeLightCore
    private val glow = 28f * density  // tokens Component.edgeLightGlow
    private val colors = intArrayOf(0xFFFF8A3D.toInt(), 0xFFFF4FA3.toInt(), 0xFFA970FF.toInt(), 0xFF2EC5FF.toInt(), 0xFFFF8A3D.toInt())
    private val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE }
    private val rect = RectF()
    private val rotation = Matrix()
    private var gradient: SweepGradient? = null
    private var angle = 0f
    private var shown = 0f      // 0 hidden .. 1 shown (spring)
    private var level = 0f      // smoothed mic level
    private var targetLevel = 0f

    private val spin = ValueAnimator.ofFloat(0f, 360f).apply {
        duration = 9000
        repeatCount = ValueAnimator.INFINITE
        interpolator = LinearInterpolator()
        addUpdateListener {
            angle = it.animatedValue as Float
            level += (targetLevel - level) * 0.25f // ~80 ms smoothing at 60 fps (tokens levelSmoothingMillis)
            invalidate()
        }
    }
    private var fade: ValueAnimator? = null

    init {
        importantForAccessibility = IMPORTANT_FOR_ACCESSIBILITY_NO
    }

    fun setLevel(value: Float) {
        targetLevel = value.coerceIn(0f, 1f)
    }

    fun show(visible: Boolean) {
        fade?.cancel()
        val spring = Spring()
        fade = ValueAnimator.ofFloat(shown, if (visible) 1f else 0f).apply {
            duration = if (visible) spring.durationMillis else 220
            interpolator = if (visible) spring else LinearInterpolator()
            addUpdateListener { shown = (it.animatedValue as Float).coerceIn(0f, 1.05f); invalidate() }
            start()
        }
        if (visible && !spin.isStarted) spin.start()
    }

    override fun onDetachedFromWindow() {
        spin.cancel()
        fade?.cancel()
        super.onDetachedFromWindow()
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        gradient = SweepGradient(w / 2f, h / 2f, colors, null)
    }

    override fun onDraw(canvas: Canvas) {
        if (shown <= 0.001f) {
            if (spin.isStarted && fade?.isRunning != true) spin.cancel()
            return
        }
        val g = gradient ?: return
        rotation.setRotate(angle, width / 2f, height / 2f)
        g.setLocalMatrix(rotation)
        paint.shader = g
        val radius = cornerRadius()
        // tokens EdgeLight: opacity 0.15 at silence .. 0.9 at full voice.
        val intensity = (0.15f + 0.75f * level) * shown.coerceAtMost(1f)
        val layers = 6
        for (i in layers downTo 0) {
            val width = core + (glow - core) * i / layers
            paint.strokeWidth = width
            paint.alpha = (255 * intensity * (if (i == 0) 1f else 0.22f * (1f - i / (layers + 1f)))).toInt().coerceIn(0, 255)
            // Every layer is centred on the screen edge, so half of each wide stroke glows inward.
            rect.set(core / 2f, core / 2f, this.width - core / 2f, height - core / 2f)
            canvas.drawRoundRect(rect, radius, radius, paint)
        }
    }

    private fun cornerRadius(): Float {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            rootWindowInsets?.getRoundedCorner(RoundedCorner.POSITION_TOP_LEFT)?.radius?.let { if (it > 0) return it.toFloat() }
        }
        return 40f * density // a common phone corner when the system doesn't report one
    }
}
