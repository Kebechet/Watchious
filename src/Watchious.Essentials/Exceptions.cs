namespace Watchious.Essentials;

// As MAUI Essentials: the user didn't allow what the call needs (location, notifications), or the app's project doesn't declare it.
public sealed class PermissionException(string message) : UnauthorizedAccessException(message);

// As MAUI Essentials: the user turned the feature off for the whole watch (the location). No question of the app's can turn it on.
public sealed class FeatureNotEnabledException(string message) : InvalidOperationException(message);

// As MAUI Essentials: the watch has no such sensor or service, as IsSupported tells beforehand.
public sealed class FeatureNotSupportedException(string message) : NotSupportedException(message);
