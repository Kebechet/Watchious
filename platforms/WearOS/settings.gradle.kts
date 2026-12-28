pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}

dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        // Robolectric's files have up to 220 MB, and Maven Central refuses them to GitHub's runners for minutes (429 Too Many
        // Requests). Google's mirror of it (https://storage-download.googleapis.com/maven-central/index.html) doesn't.
        maven("https://maven-central.storage-download.googleapis.com/maven2/") {
            content { includeGroup("org.robolectric") }
        }
        google()
        mavenCentral()
    }
}

rootProject.name = "watchious-wearos"
include(":host")
include(":messaging")
include(":health")
include(":glance")
include(":maps")
include(":media")
// Live mode's host app (Watchious.Preview's --live), the Compose host without .NET.
include(":live")
// The Kotlin of samples/Watchious.Samples.NativeViews.
include(":sample-native-views")
project(":sample-native-views").projectDir = file("../../samples/Watchious.Samples.NativeViews/WearOS")
