plugins {
    id("com.android.library")
}

android {
    namespace = "com.kebechet.watchious.glance"
    compileSdk = 37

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
    implementation("androidx.wear.watchface:watchface-complications-data-source:1.3.0")
    implementation("androidx.wear.watchface:watchface-complications-data:1.3.0")
    implementation("androidx.wear.tiles:tiles:1.6.2")
    implementation("androidx.wear.protolayout:protolayout:1.4.2")
    implementation("androidx.wear.protolayout:protolayout-expression:1.4.2")
    implementation("androidx.wear.protolayout:protolayout-material3:1.4.2")
    implementation("androidx.concurrent:concurrent-futures:1.3.0")
    // Draws the icons. Every Watchious app has it.
    compileOnly(project(":host"))
    testImplementation(project(":host"))
    testImplementation("androidx.test:core:1.7.0")
    testImplementation("junit:junit:4.13.2")
    testImplementation("org.robolectric:robolectric:4.18.1")
}

tasks.withType<Test>().configureEach {
    val entries = rootProject.file("../../tests/complications/entries.json")
    inputs.file(entries)
    systemProperty("watchious.complications", entries.path)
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
