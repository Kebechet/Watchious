namespace Watchious.Doctor.WatchFace;

/// <param name="Text">What is wrong, and what to do.</param>
/// <param name="File">Null for the app's project.</param>
/// <param name="Line">Null when it isn't known.</param>
public sealed record WatchFaceProblem(string Text, string? File = null, int? Line = null);
