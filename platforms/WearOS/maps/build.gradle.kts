plugins {
    id("com.android.library")
    id("org.jetbrains.kotlin.plugin.compose")
}

android {
    namespace = "com.kebechet.watchious.maps"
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

dependencies {
    implementation("com.google.android.gms:play-services-maps:20.1.0")
    // Every Watchious app has these.
    compileOnly(project(":host"))
    compileOnly("androidx.wear.compose:compose-material3:1.7.2")
    compileOnly("androidx.lifecycle:lifecycle-runtime-compose:2.9.4")
    compileOnly("androidx.startup:startup-runtime:1.1.1")
    testImplementation("junit:junit:4.13.2")
}

apply(from = rootProject.file("gradle/watchious-dotnet.gradle.kts"))

// .NET calls nothing in this module, so it binds nothing: see Watchious.Controls.Maps.csproj.
tasks.register("watchiousBindingApi")
