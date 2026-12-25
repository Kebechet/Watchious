package com.kebechet.watchious.host

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.wear.compose.material3.LevelIndicator
import kotlinx.coroutines.delay

// The value of the Slider or Stepper that the crown turns. The screen's edge shows it while it turns and a moment longer.
internal class ScreenLevel {
    var value by mutableStateOf<SteppedValue?>(null)
        private set
    var turns by mutableIntStateOf(0)
        private set
    var isShown by mutableStateOf(false)

    fun show(value: SteppedValue) {
        this.value = value
        turns++
        isShown = true
    }
}

internal val LocalScreenLevel = staticCompositionLocalOf<ScreenLevel?> { null }

@Composable
internal fun WithScreenLevel(content: @Composable () -> Unit) {
    val level = remember { ScreenLevel() }
    LaunchedEffect(level.turns) {
        delay(SHOWN_MILLIS)
        level.isShown = false
    }
    Box(Modifier.fillMaxSize()) {
        CompositionLocalProvider(LocalScreenLevel provides level, content = content)
        AnimatedVisibility(level.isShown, Modifier.align(Alignment.CenterStart), enter = fadeIn(), exit = fadeOut()) {
            LevelIndicator({ level.value?.fraction ?: 0f })
        }
    }
}

private const val SHOWN_MILLIS = 1000L
