package com.aethervault.coreui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.size
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.aethervault.catalog.core.ManaCostSymbols

@Composable
fun ManaCostRow(manaCost: String, modifier: Modifier = Modifier) {
    Row(modifier, horizontalArrangement = Arrangement.spacedBy(2.dp)) {
        ManaCostSymbols.enumerate(manaCost).forEach { symbol ->
            Text(
                text = symbol,
                color = manaColor(symbol),
                fontSize = 12.sp,
                fontWeight = FontWeight.Bold,
                modifier = Modifier.size(18.dp)
            )
        }
    }
}

@Composable
fun CardRulesText(text: String, modifier: Modifier = Modifier) {
    Text(text = annotateRules(text), color = TextPrimary, modifier = modifier, fontSize = 15.sp)
}

private fun manaColor(symbol: String): Color = when (symbol.uppercase()) {
    "W" -> Color(0xFFF8F4E8)
    "U" -> Color(0xFF52E3FF)
    "B" -> Color(0xFFB8A0C8)
    "R" -> Color(0xFFFF6B8A)
    "G" -> Color(0xFF4ADE80)
    else -> TextSecondary
}

private fun annotateRules(text: String): AnnotatedString = buildAnnotatedString {
    val regex = Regex("""\{([^}]+)\}""")
    var last = 0
    regex.findAll(text).forEach { match ->
        append(text.substring(last, match.range.first))
        pushStyle(SpanStyle(color = manaColor(match.groupValues[1]), fontWeight = FontWeight.Bold))
        append(match.groupValues[1])
        pop()
        last = match.range.last + 1
    }
    if (last < text.length) append(text.substring(last))
}
