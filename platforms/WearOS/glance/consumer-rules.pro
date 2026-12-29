# C# calls its static methods by name (WearOSWatchFace.cs). The receiver alone would keep only the constructor.
-keep class com.kebechet.watchious.glance.WatchiousWatchFace {
    public static void *(android.content.Context, android.os.ResultReceiver);
}
# A library of the watch, which only Wear OS 6 and later have to have.
-dontwarn com.google.wear.**
