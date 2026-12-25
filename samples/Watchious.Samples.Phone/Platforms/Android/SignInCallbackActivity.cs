using Android.App;
using Android.Content;
using Android.Content.PM;

namespace Watchious.Samples.Phone.Platforms.Android;

// Where the browser comes back to after WatchSignIn.
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = WatchSignIn.CallbackScheme)]
public sealed class SignInCallbackActivity : WebAuthenticatorCallbackActivity;
