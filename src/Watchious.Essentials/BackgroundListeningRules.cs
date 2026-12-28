namespace Watchious.Essentials;

internal static class BackgroundListeningRules
{
    public static FeatureNotSupportedException NotDeclared()
    {
        return new FeatureNotSupportedException("The app's project doesn't allow listening to the location in the background: it needs <WatchiousBackgroundLocation>true</WatchiousBackgroundLocation>.");
    }
}
