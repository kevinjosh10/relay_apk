package app.relay.ui

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.defaultMinSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicText
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.spring
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.scale
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.PathFillType
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.graphics.drawscope.translate
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import app.relay.design.tokens.RelayTokens

/** Pressable with a spoken action name (TalkBack says "double-tap to [label]"). */
fun Modifier.androidxClickable(label: String, onClick: () -> Unit): Modifier =
    this.clickable(onClickLabel = label, role = Role.Button, onClick = onClick)

/** X-style pill button: outlined, or filled for the primary action. Spring press (tokens Motion). */
@Composable
fun Pill(
    text: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    filled: Boolean = false,
    enabled: Boolean = true,
    selected: Boolean = false,
) {
    val c = LocalColors.current
    val source = remember { MutableInteractionSource() }
    val pressed by source.collectIsPressedAsState()
    val scale by animateFloatAsState(
        if (pressed) RelayTokens.Motion.pressScale else 1f,
        spring(RelayTokens.Motion.springDampingRatio, RelayTokens.Motion.springStiffness), label = "press",
    )
    val bg = when {
        filled -> c.primary
        selected -> c.surfaceHover
        else -> Color.Transparent
    }
    val fg = if (filled) c.onPrimary else c.onBackground
    Box(
        modifier
            .scale(scale)
            .defaultMinSize(minHeight = RelayTokens.Size.minTouchTarget)
            .clip(RoundedCornerShape(50))
            .background(bg)
            .border(BorderStroke(if (selected) RelayTokens.Stroke.selected else RelayTokens.Stroke.control, if (filled) c.primary else if (selected) c.onBackground else c.outline), RoundedCornerShape(50))
            .clickable(source, null, enabled = enabled, role = Role.Button, onClick = onClick)
            .padding(horizontal = 22.dp, vertical = 12.dp),
        contentAlignment = Alignment.Center,
    ) {
        BasicText(text, style = style(RelayTokens.Type.button).copy(color = if (enabled) fg else c.disabledContent), maxLines = 1, overflow = TextOverflow.Ellipsis)
    }
}

/** Mono uppercase label (display only; screen readers get the real case). */
@Composable
fun Label(text: String, modifier: Modifier = Modifier, color: Color? = null) {
    val c = LocalColors.current
    BasicText(
        text.uppercase(),
        modifier.semantics { contentDescription = text },
        style = style(RelayTokens.Type.label).copy(color = color ?: c.textSecondary),
    )
}

@Composable
fun Heading(text: String, modifier: Modifier = Modifier) {
    BasicText(text, modifier.semantics { heading() }, style = style(RelayTokens.Type.title))
}

@Composable
fun Body(text: String, modifier: Modifier = Modifier, secondary: Boolean = false) {
    val c = LocalColors.current
    BasicText(text, modifier, style = style(RelayTokens.Type.body).copy(color = if (secondary) c.textSecondary else c.onBackground))
}

/** The lowercase "relay" wordmark (Albert Sans 800 outlines from design/brand/wordmark). */
@Composable
fun Wordmark(height: Dp, modifier: Modifier = Modifier) {
    val context = LocalContext.current
    val c = LocalColors.current
    val path: Path? = remember {
        runCatching {
            val data = context.assets.open("brand/relay-wordmark.pathdata.txt").bufferedReader().use { it.readText() }
            PathParser().parsePathString(data).toPath().apply { fillType = PathFillType.NonZero }
        }.getOrNull()
    }
    val width = height * (2242f / 920f) // wordmark viewBox 0 0 2242 920
    if (path == null) {
        BasicText("relay", modifier.semantics { heading() }, style = style(RelayTokens.Type.display))
        return
    }
    Canvas(modifier.size(width, height).semantics { contentDescription = "relay"; heading() }) {
        val s = size.height / 920f
        translate(0f, 0f) { scale(s, s, pivot = androidx.compose.ui.geometry.Offset.Zero) { drawPath(path, c.onBackground) } }
    }
}

/** Outcome glyph in a ring: colour always paired with a glyph. */
@Composable
fun OutcomeBadge(glyph: String, color: Color) {
    Box(
        Modifier.size(36.dp).border(BorderStroke(1.5.dp, color), RoundedCornerShape(50)),
        contentAlignment = Alignment.Center,
    ) {
        BasicText(glyph, style = style(RelayTokens.Type.bodyStrong).copy(color = color))
    }
}

@Composable
fun FactRow(label: String, value: String) {
    Row(Modifier.padding(vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
        Label(label, Modifier.defaultMinSize(minWidth = 120.dp))
        Label(value, color = LocalColors.current.onBackground)
    }
}
