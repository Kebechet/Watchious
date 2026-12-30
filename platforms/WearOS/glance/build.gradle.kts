plugins {
    id("com.android.library")
}

android {
    namespace = "com.kebechet.watchious.glance"
    compileSdk {
        version = release(37) { minorApiLevel = 1 }
    }

    defaultConfig {
        minSdk = 30
        consumerProguardFiles("consumer-rules.pro")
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
    implementation("androidx.wear.watchface:watchface-complications-data-source:1.3.0")
    implementation("androidx.wear.watchface:watchface-complications-data:1.3.0")
    implementation("androidx.wear.tiles:tiles:1.6.2")
    implementation("androidx.wear.protolayout:protolayout:1.4.2")
    implementation("androidx.wear.protolayout:protolayout-expression:1.4.2")
    implementation("androidx.wear.protolayout:protolayout-material3:1.4.2")
    implementation("androidx.concurrent:concurrent-futures:1.3.0")
    // Draws the icons. Every Watchious app has it.
    compileOnly(project(":host"))
    // The watch's own library, with the watch faces that apps install.
    val wearSdk = files(androidComponents.sdkComponents.bootClasspath.map { it.first().asFile.resolveSibling("optional/wear-sdk.jar") })
    compileOnly(wearSdk)
    testImplementation(wearSdk)
    testImplementation(project(":host"))
    testImplementation("androidx.test:core:1.7.0")
    // Draws a Tile as the watch does.
    testImplementation("androidx.wear.tiles:tiles-renderer:1.6.2")
    // Asks the service for one as the watch does.
    testImplementation("androidx.wear.tiles:tiles-testing:1.6.2")
    testImplementation("junit:junit:4.13.2")
    testImplementation("org.robolectric:robolectric:4.19-beta-1")
}

tasks.withType<Test>().configureEach {
    val recorded = rootProject.file("../../tests/glance")
    inputs.dir(recorded)
    systemProperty("watchious.glance", recorded.path)
    val screenshots = rootProject.file("../../tests/screenshots/wearos")
    inputs.files(fileTree(screenshots))
    inputs.property("updateScreenshots", providers.environmentVariable("WATCHIOUS_UPDATE_SCREENSHOTS").orElse(""))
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

// .NET calls nothing in this module, so it binds nothing: see Watchious.Glance.csproj.
tasks.register("watchiousBindingApi")
