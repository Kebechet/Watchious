namespace Watchious.Essentials;

// What Wear OS's host does under IPermissions, for Watchious's own packages whose permissions have no type in Permissions
// (Watchious.Health).
internal interface IRuntimePermissions
{
    // Whether the app's manifest, with those of its packages merged in, asks for the permission.
    bool IsDeclared(string permission);

    // Asks for all of them at once, and tells whether Android showed its question. It shows none for permissions that the user
    // granted or refused for good.
    Task<bool> RequestAsync(IReadOnlyCollection<string> permissions, CancellationToken cancellationToken = default);
}
