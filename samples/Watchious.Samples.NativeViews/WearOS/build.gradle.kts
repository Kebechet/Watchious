plugins {
    id("com.android.library")
    id("org.jetbrains.kotlin.plugin.compose")
}

android {
    namespace = "com.kebechet.watchious.samples.nativeviews"
    compileSdk = 37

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
}

// All of them are in the app already: Kebechet.Watchious.Hosts.WearOS brings them.
dependencies {
    compileOnly(project(":host"))
    compileOnly("androidx.wear.compose:compose-foundation:1.7.2")
    compileOnly("androidx.startup:startup-runtime:1.1.1")
}
