plugins {
    id("com.android.library")
}

android {
    namespace = "com.kebechet.watchious.health"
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

    testOptions {
        unitTests.isIncludeAndroidResources = true
    }
}

// The same Android as the host's tests run on, fetched by Gradle for the same reason (host/build.gradle.kts).
val robolectricAndroid = configurations.create("robolectricAndroid") { isTransitive = false }

dependencies {
    robolectricAndroid("org.robolectric:android-all-instrumented:16-robolectric-13921718-2-i7")
    implementation("androidx.health:health-services-client:1.1.0")
    // The ongoing activity of a running workout, from Microsoft's Xamarin.AndroidX.Wear.Ongoing in .NET.
    implementation("androidx.wear:wear-ongoing:1.1.0")
    // Health Services returns ListenableFuture, but ships Guava for runtime only.
    compileOnly("com.google.guava:guava:32.0.1-android")
    testImplementation("com.google.guava:guava:32.0.1-android")
    testImplementation("androidx.test:core:1.7.0")
    testImplementation("junit:junit:4.13.2")
    testImplementation("org.robolectric:robolectric:4.19-beta-1")
}

tasks.withType<Test>().configureEach {
    inputs.files(robolectricAndroid)
    jvmArgumentProviders += CommandLineArgumentProvider {
        listOf("-Drobolectric.offline=true", "-Drobolectric.dependency.dir=${robolectricAndroid.singleFile.parent}")
    }
    // Robolectric loads a native library.
    jvmArgs("--enable-native-access=ALL-UNNAMED")
}

apply(from = rootProject.file("gradle/watchious-dotnet.gradle.kts"))

// The .NET binding generator binds this jar, not the AAR: see Watchious.Health.csproj.
tasks.register<Jar>("watchiousBindingApi") {
    from(tasks.named<JavaCompile>("compileReleaseJavaWithJavac").flatMap { it.destinationDirectory }) {
        // Not the anonymous class that implements Health Services' callback, which .NET can't see.
        include("com/kebechet/watchious/health/WatchiousHealthServices.class")
        include("com/kebechet/watchious/health/WatchiousHealthServices\$Listener.class")
        include("com/kebechet/watchious/health/WatchiousHealthServices\$CapabilitiesCallback.class")
        include("com/kebechet/watchious/health/WatchiousHealthServices\$StartCallback.class")
        include("com/kebechet/watchious/health/WatchiousHealthServices\$Callback.class")
        include("com/kebechet/watchious/health/WatchiousHealthServices\$LapCallback.class")
        include("com/kebechet/watchious/health/WatchiousHealthServices\$RecoveryCallback.class")
        include("com/kebechet/watchious/health/WatchiousHeartRate.class")
        include("com/kebechet/watchious/health/WatchiousHeartRate\$Listener.class")
        include("com/kebechet/watchious/health/WatchiousHeartRate\$BackgroundListener.class")
        include("com/kebechet/watchious/health/WatchiousHeartRate\$SupportCallback.class")
        include("com/kebechet/watchious/health/WatchiousDailyTotals.class")
        include("com/kebechet/watchious/health/WatchiousDailyTotals\$Listener.class")
        include("com/kebechet/watchious/health/WatchiousDailyTotals\$SupportCallback.class")
    }
    archiveFileName.set("watchious-health-api.jar")
    destinationDirectory.set(layout.buildDirectory.dir("watchious-binding"))
}
