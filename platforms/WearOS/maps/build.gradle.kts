plugins {
    id("com.android.library")
    id("org.jetbrains.kotlin.plugin.compose")
}

android {
    namespace = "com.kebechet.watchious.maps"
    compileSdk {
        version = release(37) { minorApiLevel = 1 }
    }

    defaultConfig {
        minSdk = 30
    }

    buildFeatures {
        compose = true
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    testOptions {
        unitTests.isIncludeAndroidResources = true
    }
}

// Compares the pictures, as in the host's tests.
androidComponents {
    onVariants { variant -> variant.hostTests.values.forEach { it.sources.kotlin?.addStaticSourceDirectory("../testing") } }
}

// The same Android as the host's tests run on, fetched by Gradle for the same reason (host/build.gradle.kts).
val robolectricAndroid = configurations.create("robolectricAndroid") { isTransitive = false }

dependencies {
    robolectricAndroid("org.robolectric:android-all-instrumented:16-robolectric-13921718-2-i7")
    implementation("com.google.android.gms:play-services-maps:20.1.0")
    // Every Watchious app has these.
    compileOnly(project(":host"))
    compileOnly("androidx.wear.compose:compose-material3:1.8.0-beta01")
    compileOnly("androidx.lifecycle:lifecycle-runtime-compose:2.9.4")
    compileOnly("androidx.startup:startup-runtime:1.1.1")
    testImplementation(project(":host"))
    testImplementation("androidx.wear.compose:compose-material3:1.8.0-beta01")
    testImplementation("androidx.lifecycle:lifecycle-runtime-compose:2.9.4")
    testImplementation("androidx.startup:startup-runtime:1.1.1")
    testImplementation("junit:junit:4.13.2")
    testImplementation("org.robolectric:robolectric:4.19-beta-1")
    testImplementation("androidx.compose.ui:ui-test-junit4:1.10.0")
    debugImplementation("androidx.compose.ui:ui-test-manifest:1.10.0")
    // As in the host's tests.
    testRuntimeOnly(files(androidComponents.sdkComponents.bootClasspath.map { it.first().asFile.resolveSibling("optional/wear-sdk.jar") }))
}

// The tests replay what the C# renderer sends for a page with a map: see tests/Watchious.Core.Tests/MapTests.cs.
tasks.withType<Test>().configureEach {
    val recorded = rootProject.file("../../tests/maps")
    val screenshots = rootProject.file("../../tests/screenshots/wearos")
    inputs.dir(recorded)
    inputs.files(fileTree(screenshots))
    inputs.property("updateScreenshots", providers.environmentVariable("WATCHIOUS_UPDATE_SCREENSHOTS").orElse(""))
    systemProperty("watchious.maps", recorded.path)
    systemProperty("watchious.screenshots", screenshots.path)
    systemProperty("watchious.screenshots.results", layout.buildDirectory.dir("screenshots").get().asFile.path)
    inputs.files(robolectricAndroid)
    jvmArgumentProviders += CommandLineArgumentProvider {
        listOf("-Drobolectric.offline=true", "-Drobolectric.dependency.dir=${robolectricAndroid.singleFile.parent}")
    }
    // Robolectric loads a native library.
    jvmArgs("--enable-native-access=ALL-UNNAMED")
}

apply(from = rootProject.file("gradle/watchious-dotnet.gradle.kts"))

// .NET calls nothing in this module, so it binds nothing: see Watchious.Controls.Maps.csproj.
tasks.register("watchiousBindingApi")
