namespace Watchious.Essentials;

// The activity that shows the app now, for Watchious's own packages that open a screen of Android's (Watchious.Authentication, Watchious.InAppBilling). Only the
// Wear OS host has it.
internal interface IAppActivity
{
    // An Android.App.Activity, which this assembly doesn't know. Null while there is none.
    object? Activity { get; }
}
