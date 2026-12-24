package com.kebechet.watchious.health;

// WatchiousWorkoutService in the app's own process, for an app with an Application class in C#: Android creates one in every
// process, and it fails in one without .NET. The workout ends with the app's process then.
public final class WatchiousInAppWorkoutService extends WatchiousWorkoutService {
}
