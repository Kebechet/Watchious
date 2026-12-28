namespace Watchious.Essentials;

/// <summary>
/// As MAUI Essentials: the user didn't allow what the call needs (location, notifications), or the app's project doesn't
/// declare it.
/// </summary>
public sealed class PermissionException(string message) : UnauthorizedAccessException(message);

/// <summary>
/// As MAUI Essentials: the user turned the feature off for the whole watch (the location). No question of the app's can turn it
/// on.
/// </summary>
public sealed class FeatureNotEnabledException(string message) : InvalidOperationException(message);

/// <summary>As MAUI Essentials: the watch has no such sensor or service, as IsSupported tells beforehand.</summary>
public sealed class FeatureNotSupportedException(string message) : NotSupportedException(message);

/// <summary>What the app asked for happens on the phone, and none is near.</summary>
/// <param name="message">What the app wanted there.</param>
public sealed class PhoneUnavailableException(string message) : IOException(message);
