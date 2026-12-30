plugins {
    id("com.android.library")
}

android {
    namespace = "com.kebechet.watchious.media"
    compileSdk {
        version = release(37) { minorApiLevel = 1 }
    }
    enableKotlin = false

    defaultConfig {
        minSdk = 30
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

dependencies {
    implementation("androidx.media3:media3-common:1.11.1")
    implementation("androidx.media3:media3-exoplayer:1.11.1")
    // For streams of radio stations, which an Apple Watch plays too.
    implementation("androidx.media3:media3-exoplayer-hls:1.11.1")
    implementation("androidx.media3:media3-session:1.11.1")
    // Media3 takes and returns ListenableFuture, but ships Guava for runtime only.
    compileOnly("com.google.guava:guava:33.3.1-android")
}

apply(from = rootProject.file("gradle/watchious-dotnet.gradle.kts"))

// The .NET binding generator binds this jar, not the AAR: see Watchious.Media.csproj.
tasks.register<Jar>("watchiousBindingApi") {
    from(tasks.named<JavaCompile>("compileReleaseJavaWithJavac").flatMap { it.destinationDirectory }) {
        include("com/kebechet/watchious/media/WatchiousMediaPlayer.class")
        include("com/kebechet/watchious/media/WatchiousMediaPlayer\$Listener.class")
    }
    archiveFileName.set("watchious-media-api.jar")
    destinationDirectory.set(layout.buildDirectory.dir("watchious-binding"))
}
