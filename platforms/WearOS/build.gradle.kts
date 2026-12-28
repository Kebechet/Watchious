plugins {
    id("com.android.application") version "9.3.3" apply false
    id("com.android.library") version "9.3.3" apply false
    // Also the version of Kotlin itself, which Android's plugin brings. At most that of Xamarin.Kotlin.StdLib in
    // Watchious.Hosts.WearOS.csproj, the Kotlin library that the .NET apps run with.
    id("org.jetbrains.kotlin.plugin.compose") version "2.4.21" apply false
}

// The compiler knows only the newest Android, and the apps run on Android 11 too. lintRelease finds a call that came later, which would
// throw a NoSuchMethodError there.
subprojects {
    plugins.withType<com.android.build.gradle.api.AndroidBasePlugin> {
        extensions.configure<com.android.build.api.dsl.CommonExtension> {
            lint.checkOnly += "NewApi"
        }
    }
}
