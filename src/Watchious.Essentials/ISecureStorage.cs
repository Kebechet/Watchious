namespace Watchious.Essentials;

/// <summary>
/// MAUI Essentials' ISecureStorage: small secrets such as tokens, encrypted by the platform (the Keychain on watchOS, a key in
/// the Android Keystore on Wear OS).
/// </summary>
/// <remarks>
/// A value that can no longer be decrypted reads as missing.
/// </remarks>
public interface ISecureStorage
{
    /// <summary>Reads a secret.</summary>
    /// <param name="key">The secret's name.</param>
    /// <returns>The secret, or null when there is none.</returns>
    Task<string?> GetAsync(string key);

    /// <summary>Keeps a secret, in place of an earlier one.</summary>
    /// <param name="key">The secret's name.</param>
    /// <param name="value">The secret.</param>
    /// <returns>A task that ends once it is stored.</returns>
    Task SetAsync(string key, string value);

    /// <summary>Deletes a secret.</summary>
    /// <param name="key">The secret's name.</param>
    /// <returns>True when there was one.</returns>
    bool Remove(string key);

    /// <summary>Deletes all of the app's secrets.</summary>
    void RemoveAll();
}
