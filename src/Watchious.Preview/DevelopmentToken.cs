using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Watchious.Preview;

// The secret in the addresses of live mode and the inspector (http://localhost:5293/<token>), without which they refuse
// a request: they run the app and tap in it for whoever reaches their port, which can be every device on the network.
// One per user of the computer, kept between runs, so that a restarted app gets its live host back, and either of the
// two can start first. The WatchiousLive target reads or creates the same file (Watchious.Sdk.Live.targets).
internal static class DevelopmentToken
{
    private const int MinimumLength = 32;

    public static string ReadOrCreate()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return string.IsNullOrEmpty(home) ? Create() : ReadOrCreate(Path.Combine(home, ".watchious", "development-token"));
    }

    internal static string ReadOrCreate(string path)
    {
        var token = Create();
        try
        {
            if (File.Exists(path))
            {
                var saved = File.ReadAllText(path).Trim();
                if (saved.Length >= MinimumLength && saved.All(char.IsAsciiLetterOrDigit))
                {
                    return saved;
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using var writer = new StreamWriter(path, options);
            writer.Write(token);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nowhere to keep it: this run has a token of its own, which it prints.
        }

        return token;
    }

    // The rest of the server sees the address without the token.
    public static void UseDevelopmentToken(this WebApplication web, string token)
    {
        web.Use((context, next) => RequireTokenAsync(context, next, token));
        // Before the first middleware otherwise, where the token is still part of the path.
        web.UseRouting();
    }

    private static Task RequireTokenAsync(HttpContext context, RequestDelegate next, string token)
    {
        var path = context.Request.Path.Value ?? "";
        var end = path.IndexOf('/', Math.Min(1, path.Length));
        var given = path[..(end < 0 ? path.Length : end)].TrimStart('/');
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(token)))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return context.Response.WriteAsync("This address has no token, or an old one: use the one that dotnet run printed.");
        }

        if (end < 0)
        {
            // The page names its files relative to its own address.
            context.Response.Redirect($"/{token}/{context.Request.QueryString}");
            return Task.CompletedTask;
        }

        context.Request.PathBase = path[..end];
        context.Request.Path = path[end..];
        return next(context);
    }

    private static string Create()
    {
        return RandomNumberGenerator.GetHexString(MinimumLength, lowercase: true);
    }
}
