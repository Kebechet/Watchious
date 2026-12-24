plugins {
    id("com.android.application") version "9.3.3" apply false
    id("com.android.library") version "9.3.3" apply false
    // Also the version of Kotlin itself, which Android's plugin brings. At most that of Xamarin.Kotlin.StdLib in
    // Watchious.Hosts.WearOS.csproj, the Kotlin library that the .NET apps run with.
    id("org.jetbrains.kotlin.plugin.compose") version "2.4.21" apply false
}
