package com.aethervault.coreui

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

val Primary = Color(0xFF52E3FF)
val PrimaryDark = Color(0xFF1FB8D6)
val Accent = Color(0xFFA78BFA)
val OnPrimary = Color(0xFF061023)
val Background = Color(0xFF070B1A)
val Surface = Color(0xFF0E1430)
val CardBackground = Color(0xFF161D3F)
val PanelStroke = Color(0xFF2A3560)
val TextPrimary = Color(0xFFEEF3FF)
val TextSecondary = Color(0xFF98A6D4)
val ErrorColor = Color(0xFFFF6B8A)
val LegalGreen = Color(0xFF4ADE80)
val BannedRed = Color(0xFFFF5C7A)
val RestrictedYellow = Color(0xFFFFD166)

private val Scheme = darkColorScheme(
    primary = Primary,
    onPrimary = OnPrimary,
    secondary = Accent,
    background = Background,
    surface = Surface,
    onBackground = TextPrimary,
    onSurface = TextPrimary,
    error = ErrorColor
)

@Composable
fun AetherVaultTheme(content: @Composable () -> Unit) {
    MaterialTheme(colorScheme = Scheme, content = content)
}
