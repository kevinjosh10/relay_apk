package app.relay.service

import android.animation.Animator
import android.animation.AnimatorListenerAdapter
import android.content.Context
import android.graphics.Canvas
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Typeface
import android.text.TextUtils
import android.view.Gravity
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.TextView
import app.relay.data.Outcome
import app.relay.ui.Spring

/**
 * The phone's notch-like pop: a black pill that drops from the top of the screen. While Relay works
 * it shows "Step n of N" with honest progress; when a step finishes it shows the result with a
 * coloured glyph (colour is always paired with a glyph), then rises away. Never takes touches.
 */
@android.annotation.SuppressLint("ViewConstructor") // built in code only, never inflated
class PopView(context: Context, private val sans: Typeface?, private val mono: Typeface?) : FrameLayout(context) {
    private val density = resources.displayMetrics.density
    private val pill = Pill()
    private val glyph = TextView(context)
    private val title = TextView(context)
    private val detail = TextView(context)
    private var hideAt = 0L
    private var shown = false
    private val hide = Runnable { if (System.currentTimeMillis() >= hideAt) retract() }

    init {
        importantForAccessibility = IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS
        clipChildren = false
        val pad = (16 * density).toInt()
        val row = LinearLayout(context).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(pad + (4 * density).toInt(), pad - (4 * density).toInt(), pad + (8 * density).toInt(), pad - (4 * density).toInt())
        }
        glyph.apply {
            textSize = 18f
            typeface = sans ?: Typeface.DEFAULT_BOLD
            setPadding(0, 0, (12 * density).toInt(), 0)
        }
        val texts = LinearLayout(context).apply { orientation = LinearLayout.VERTICAL }
        title.apply {
            textSize = 15f
            setTextColor(0xFFEDEDED.toInt())
            typeface = sans ?: Typeface.DEFAULT
            maxLines = 2
            ellipsize = TextUtils.TruncateAt.END
        }
        detail.apply {
            textSize = 11f
            letterSpacing = 0.04f
            setTextColor(0xFFA3A3A3.toInt())
            typeface = mono ?: Typeface.MONOSPACE
            maxLines = 1
        }
        texts.addView(title)
        texts.addView(detail)
        row.addView(glyph)
        row.addView(texts)
        pill.addView(row)
        addView(pill, LayoutParams(LayoutParams.WRAP_CONTENT, LayoutParams.WRAP_CONTENT, Gravity.CENTER_HORIZONTAL or Gravity.TOP))
        pill.translationY = -400 * density
        pill.alpha = 0f
    }

    /** Sit just below the status bar / camera cutout, wherever this phone puts it. */
    override fun onApplyWindowInsets(insets: android.view.WindowInsets): android.view.WindowInsets {
        val top = if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.R) {
            insets.getInsets(android.view.WindowInsets.Type.statusBars() or android.view.WindowInsets.Type.displayCutout()).top
        } else {
            @Suppress("DEPRECATION") insets.systemWindowInsetTop
        }
        setPadding(0, top + (6 * density).toInt(), 0, 0)
        return insets
    }

    /** Working: "Step 2 of 3", the step's description and a progress bar (the real step count). */
    fun working(step: Int, total: Int, text: String) {
        glyph.text = "●"
        glyph.setTextColor(0xFF4C8DFF.toInt()) // info blue
        title.text = text
        detail.text = if (total > 0) "STEP $step OF $total" else "STEP $step"
        pill.progress = if (total > 0) step.toFloat() / total else -1f
        hideAt = Long.MAX_VALUE
        drop()
    }

    /** A finished step: shown for a moment, then the pill rises away. */
    fun result(text: String, outcome: Outcome) {
        val (g, color, label) = when (outcome) {
            Outcome.Completed -> Triple("✓", 0xFF3DD68C.toInt(), "DONE")
            Outcome.Failed -> Triple("✕", 0xFFFF6369.toInt(), "DIDN'T WORK")
            Outcome.Cancelled -> Triple("−", 0xFFA3A3A3.toInt(), "NOT DONE")
            Outcome.Pending -> Triple("!", 0xFFFFB224.toInt(), "NOT CONFIRMED")
        }
        glyph.text = g
        glyph.setTextColor(color)
        title.text = text
        detail.text = label
        pill.progress = -1f
        hideAt = System.currentTimeMillis() + 2600
        drop()
        removeCallbacks(hide)
        postDelayed(hide, 2650)
    }

    fun idle() {
        if (hideAt == Long.MAX_VALUE) {
            hideAt = System.currentTimeMillis()
            retract()
        }
    }

    private fun drop() {
        if (shown) return
        shown = true
        pill.animate().cancel()
        pill.scaleX = 0.92f
        pill.scaleY = 0.92f
        val spring = Spring()
        pill.animate().translationY(0f).alpha(1f).scaleX(1f).scaleY(1f)
            .setDuration(spring.durationMillis).setInterpolator(spring).setListener(null).start()
    }

    private fun retract() {
        if (!shown) return
        shown = false
        pill.animate().cancel()
        pill.animate().translationY(-pill.height - 40 * density).alpha(0f).setDuration(240)
            .setInterpolator(android.view.animation.PathInterpolator(0.3f, 0f, 1f, 1f))
            .setListener(object : AnimatorListenerAdapter() {
                override fun onAnimationEnd(animation: Animator) = Unit
            }).start()
    }

    /** The black capsule with an optional progress line along its bottom edge. */
    private inner class Pill : FrameLayout(context) {
        private val fill = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = 0xFF000000.toInt() }
        private val stroke = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE
            strokeWidth = 1f * density
            color = 0xFF2E2E2E.toInt()
        }
        private val bar = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = 0xFF4C8DFF.toInt() }
        private val r = RectF()
        var progress = -1f
            set(value) {
                field = value
                invalidate()
            }

        init {
            setWillNotDraw(false)
            minimumWidth = (180 * density).toInt()
        }

        override fun onDraw(canvas: Canvas) {
            r.set(0f, 0f, width.toFloat(), height.toFloat())
            val radius = height / 2f
            canvas.drawRoundRect(r, radius, radius, fill)
            canvas.drawRoundRect(r, radius, radius, stroke)
            if (progress >= 0f) {
                val inset = radius * 0.8f
                val y = height - 5f * density
                val w = (width - 2 * inset) * progress.coerceIn(0f, 1f)
                bar.strokeWidth = 3f * density
                bar.strokeCap = Paint.Cap.ROUND
                bar.style = Paint.Style.STROKE
                if (w > 0) canvas.drawLine(inset, y, inset + w, y, bar)
            }
            super.onDraw(canvas)
        }
    }
}
