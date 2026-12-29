using System.Security.Cryptography;

namespace Watchious.Doctor.WatchFace;

/// <summary>
/// Google's program that checks a face and gives the token without which no watch takes it. Kept in the user's folder, as it has 9 MB and
/// is the same for all apps.
/// </summary>
// https://developer.android.com/training/wearables/watch-face-push#validation
public sealed class WatchFaceValidator(HttpMessageHandler handler, string folder)
{
    private const string Version = "1.1.0-alpha01";

    private const string Address =
        $"https://dl.google.com/android/maven2/com/google/android/wearable/watchface/validator/validator-push-cli/{Version}/validator-push-cli-{Version}.jar";

    private const string Sha256 = "04dc20a0994df3eaebf025e107f7589c147b2ce8a2c628745e01a5c0a63fe4dd";

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".watchious", "watch-face-validator");

    /// <summary>The path of the jar.</summary>
    /// <exception cref="HttpRequestException">It can't be downloaded.</exception>
    /// <exception cref="InvalidDataException">What came isn't Google's file.</exception>
    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, $"validator-push-cli-{Version}.jar");
        if (File.Exists(path))
        {
            return path;
        }

        using var client = new HttpClient(handler, disposeHandler: false);
        var content = await client.GetByteArrayAsync(Address, cancellationToken);
        if (Convert.ToHexStringLower(SHA256.HashData(content)) != Sha256)
        {
            throw new InvalidDataException($"{Address} isn't the file that Watchious knows.");
        }

        // Two builds may do this at the same time.
        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, Path.GetRandomFileName());
        await File.WriteAllBytesAsync(temporary, content, cancellationToken);
        File.Move(temporary, path, overwrite: true);
        return path;
    }
}
