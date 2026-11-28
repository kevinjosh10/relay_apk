package app.relay.ui

import android.content.Context
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.remember
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import app.relay.design.tokens.RelayColors
import app.relay.design.tokens.RelayFamily
import app.relay.design.tokens.RelayTokens
import app.relay.design.tokens.RelayTypeSpec
import app.relay.service.Fonts

/** Fonts actually present in this build (General Sans is fetched locally; system sans otherwise). */
data class RelayFonts(val sans: FontFamily, val sansMedium: FontFamily, val mono: FontFamily)

val LocalColors = staticCompositionLocalOf { RelayTokens.Default }
val LocalFonts = staticCompositionLocalOf { RelayFonts(FontFamily.SansSerif, FontFamily.SansSerif, FontFamily.Monospace) }

fun relayFonts(context: Context): RelayFonts {
    val f = Fonts.load(context)
    return RelayFonts(
        sans = f.sans?.let { FontFamily(it) } ?: FontFamily.SansSerif,
        sansMedium = f.sansMedium?.let { FontFamily(it) } ?: FontFamily.SansSerif,
        mono = f.mono?.let { FontFamily(it) } ?: FontFamily.Monospace,
    )
}

@Composable
fun RelayTheme(highContrast: Boolean, content: @Composable () -> Unit) {
    val context = LocalContext.current
    val fonts = remember { relayFonts(context) }
    CompositionLocalProvider(
        LocalColors provides if (highContrast) RelayTokens.HighContrast else RelayTokens.Default,
        LocalFonts provides fonts,
        content = content,
    )
}

/** A token type spec as a Compose text style. Labels are uppercased at the call site (display only). */
@Composable
fun style(spec: RelayTypeSpec, colors: RelayColors = LocalColors.current): TextStyle {
    val fonts = LocalFonts.current
    val family = when {
        spec.family == RelayFamily.Mono -> fonts.mono
        spec.weight >= 500 -> fonts.sansMedium
        else -> fonts.sans
    }
    return TextStyle(
        color = colors.onBackground,
        fontFamily = family,
        fontWeight = FontWeight(spec.weight),
        fontSize = spec.size,
        lineHeight = spec.lineHeight,
        letterSpacing = spec.tracking,
        textAlign = TextAlign.Start,
    )
}
