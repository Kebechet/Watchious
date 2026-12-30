plugins {
    id("com.android.library")
    id("org.jetbrains.kotlin.plugin.compose")
}

android {
    namespace = "com.kebechet.watchious.host"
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

androidComponents {
    // Compares the pictures, also those of :glance.
    onVariants { variant -> variant.hostTests.values.forEach { it.sources.kotlin?.addStaticSourceDirectory("../testing") } }
    // The images of the golden files. A library's unit tests see only the resources of the build they test.
    onVariants(selector().withBuildType("debug")) { it.sources.res?.addStaticSourceDirectory("../../../tests/images/wearos") }
}

// The Android that Robolectric 4.19-beta-1 runs the tests on (@Config(sdk = [36])). It would download it by itself, but only once and
// without Gradle's cache, and Maven Central refuses a request now and then in CI.
val robolectricAndroid = configurations.create("robolectricAndroid") { isTransitive = false }

dependencies {
    robolectricAndroid("org.robolectric:android-all-instrumented:16-robolectric-13921718-2-i7")
    implementation("androidx.wear.compose:compose-material3:1.8.0-beta01")
    implementation("androidx.wear.compose:compose-foundation:1.8.0-beta01")
    // Image's icons. The .NET app gets the same version from Xamarin.AndroidX.Compose.Material.Icons.Extended.
    implementation("androidx.compose.material:material-icons-extended:1.7.8")
    implementation("androidx.core:core:1.16.0")
    // The system's full-screen text input.
    implementation("androidx.wear:wear-input:1.2.0")
    implementation("androidx.lifecycle:lifecycle-runtime:2.9.4")
    implementation("androidx.savedstate:savedstate:1.3.3")
    testImplementation("junit:junit:4.13.2")
    // Draws the controls on the JVM. Compose's test libraries have the version of Compose that Wear Compose brings.
    testImplementation("org.robolectric:robolectric:4.19-beta-1")
    testImplementation("androidx.wear:wear-core:1.2.0-beta01")
    testImplementation("androidx.compose.ui:ui-test-junit4:1.10.0")
    debugImplementation("androidx.compose.ui:ui-test-manifest:1.10.0")
    // Robolectric looks at every method of Wear Compose's gesture classes, whose types are in this library of the watch.
    testRuntimeOnly(files(androidComponents.sdkComponents.bootClasspath.map { it.first().asFile.resolveSibling("optional/wear-sdk.jar") }))
}

// The tests replay what the C# renderer sends: see tests/Watchious.Core.Tests/GoldenFile.cs.
tasks.withType<Test>().configureEach {
    val golden = rootProject.file("../../tests/golden")
    val artifacts = rootProject.file("../../artifacts")
    val fonts = rootProject.file("../../samples/Watchious.Samples.Counter.App/Resources/Fonts")
    val screenshots = rootProject.file("../../tests/screenshots/wearos")
    val materialIcons = rootProject.file("../../src/Watchious.SourceGenerators/MaterialIcons.txt")
    inputs.dir(golden)
    inputs.dir(fonts)
    inputs.file(materialIcons)
    inputs.files(fileTree(artifacts.resolve("sample-pages")))
    inputs.files(fileTree(artifacts.resolve("examples")))
    inputs.files(fileTree(screenshots))
    inputs.property("updateScreenshots", providers.environmentVariable("WATCHIOUS_UPDATE_SCREENSHOTS").orElse(""))
    systemProperty("watchious.golden", golden.path)
    systemProperty("watchious.artifacts", artifacts.path)
    systemProperty("watchious.fonts", fonts.path)
    systemProperty("watchious.materialIcons", materialIcons.path)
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

// The .NET binding generator binds this jar, not the AAR: see Watchious.Hosts.WearOS.csproj.
tasks.register<Jar>("watchiousBindingApi") {
    from(tasks.named<JavaCompile>("compileReleaseJavaWithJavac").flatMap { it.destinationDirectory }) {
        include("com/kebechet/watchious/host/WatchiousComposeHost.class")
        include("com/kebechet/watchious/host/WatchiousEventListener.class")
    }
    archiveFileName.set("watchious-host-api.jar")
    destinationDirectory.set(layout.buildDirectory.dir("watchious-binding"))
}
