using System.Text.RegularExpressions;

namespace Watchious.Doctor.WatchFace;

/// <summary>Builds the app's watch face: an APK in the app's assets, which Wear OS installs with the app.</summary>
public sealed partial class WatchFaceCommand(ICommandRunner runner, WatchFaceValidator validator, WatchFaceSettings settings, TextWriter output)
{
    /// <summary>The key's passwords are in these variables. The settings are a file that stays.</summary>
    public const string StorePasswordVariable = "WATCHIOUS_KEY_STORE_PASS";
    public const string KeyPasswordVariable = "WATCHIOUS_KEY_PASS";

    private const string Code = "047";

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    private string Files => Path.Combine(settings.Output, "files");

    private string Work => Path.Combine(settings.Output, "work");

    /// <returns>1 after errors, which it writes in MSBuild's format.</returns>
    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var problems = new List<WatchFaceProblem>();
        var created = WatchFaceFiles.Create(settings, problems);
        if (created is not null)
        {
            GeneratedFiles.Write(Files, created.Value.Files);
            var token = await BuildAsync(problems, cancellationToken);
            if (token is not null)
            {
                await File.WriteAllTextAsync(Path.Combine(settings.Output, "app-manifest.xml"),
                    WatchFaceFiles.CreateAppManifest(settings.AppPackage, token, created.Value.Fingerprint), cancellationToken);
                return 0;
            }
        }

        foreach (var problem in problems)
        {
            var place = problem.File is null ? settings.Project : problem.Line is null ? problem.File : $"{problem.File}({problem.Line})";
            output.WriteLine($"{place} : error WATCHIOUS{Code}: Watchious: {problem.Text} ({settings.HelpLink}{Code})");
        }

        return 1;
    }

    // The validator's token. Null after a problem.
    private async Task<string?> BuildAsync(List<WatchFaceProblem> problems, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Work);
        var resources = Path.Combine(Work, "resources.zip");
        var linked = Path.Combine(Work, "linked.apk");
        var aligned = Path.Combine(Work, "aligned.apk");
        var signed = Path.Combine(Work, "signed.apk");
        Command[] steps =
        [
            new(settings.Aapt2, ["compile", "--dir", Path.Combine(Files, "res"), "-o", resources]),
            new(settings.Aapt2, ["link", "-o", linked, "--manifest", Path.Combine(Files, WatchFaceFiles.Manifest), "-I", settings.PlatformJar, resources]),
            new(settings.ZipAlign, ["-f", "4", linked, aligned]),
            // With the app's key: a watch takes a new version of the face only with the key of the one that it has.
            new(settings.Java,
            [
                "-jar", settings.ApkSigner, "sign", "--ks", settings.KeyStore, "--ks-key-alias", settings.KeyAlias,
                "--ks-pass", GetPassword(StorePasswordVariable), "--key-pass", GetPassword(KeyPasswordVariable),
                "--v4-signing-enabled", "false", "--out", signed, aligned,
            ]),
        ];
        foreach (var step in steps)
        {
            var result = await runner.RunAsync(step, Timeout);
            if (!result.IsSuccess)
            {
                problems.AddRange(ReadProblems(step, result));
                return null;
            }
        }

        var token = await ValidateAsync(signed, problems, cancellationToken);
        if (token is not null)
        {
            File.Copy(signed, Path.Combine(settings.Output, "default_watchface.apk"), overwrite: true);
        }

        return token;
    }

    private async Task<string?> ValidateAsync(string face, List<WatchFaceProblem> problems, CancellationToken cancellationToken)
    {
        string jar;
        try
        {
            jar = settings.Validator ?? await validator.GetAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidDataException or IOException or TaskCanceledException)
        {
            problems.Add(new WatchFaceProblem(
                $"Google's validator for watch faces can't be downloaded: {exception.Message} Try again, or give the build a copy with the property WatchiousWatchFaceValidator."));
            return null;
        }

        var result = await runner.RunAsync(new Command(settings.Java, ["-jar", jar, $"--apk_path={Path.GetFullPath(face)}", $"--package_name={settings.AppPackage}"]), Timeout);
        // Its exit code is 0 for a face with mistakes as well.
        var token = TokenPattern().Match(result.Output);
        if (token.Success)
        {
            return token.Groups[1].Value;
        }

        var definition = Path.Combine(settings.Folder, "raw", "watchface.xml");
        var mistakes = MistakePattern().Matches($"{result.Error}\n{result.Output}").Select(match => match.Groups[1].Value.Trim()).Distinct().ToList();
        // These say the same, but not where.
        if (mistakes.Count > 1)
        {
            mistakes.RemoveAll(mistake => mistake.StartsWith("The content of the watchface definition files does not match", StringComparison.Ordinal));
        }

        problems.AddRange(mistakes.Select(mistake => new WatchFaceProblem($"Google's validator refuses the watch face: {mistake}", definition)));
        if (mistakes.Count == 0)
        {
            problems.Add(new WatchFaceProblem($"Google's validator for watch faces failed: {result.Problem}"));
        }

        return null;
    }

    // aapt2 names the copies in the output.
    private IEnumerable<WatchFaceProblem> ReadProblems(Command step, CommandResult result)
    {
        var name = step.Arguments.Contains(settings.ApkSigner) ? "apksigner" : Path.GetFileNameWithoutExtension(step.FileName);
        var errors = $"{result.Error}\n{result.Output}".Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.Contains("error:", StringComparison.Ordinal))
            .Select(line => line.Replace(Path.Combine(Files, "res"), settings.Folder.TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .ToList();
        return errors.Count > 0
            ? errors.Select(error => new WatchFaceProblem($"{name} can't build the watch face: {error}"))
            : [new WatchFaceProblem($"{name} can't build the watch face: {result.Problem}")];
    }

    // As .NET for Android's own AndroidSigningStorePass: env:NAME, file:PATH, or the password itself, which stays in the variable.
    private static string GetPassword(string variable)
    {
        var password = Environment.GetEnvironmentVariable(variable) ?? string.Empty;
        return password.StartsWith("env:", StringComparison.Ordinal) || password.StartsWith("file:", StringComparison.Ordinal) ? password : $"env:{variable}";
    }

    [GeneratedRegex(@"generated token: (\S+)")]
    private static partial Regex TokenPattern();

    [GeneratedRegex(@"(?:SEVERE: |failureMessage=)(.+?)(?:\}?\r?$)", RegexOptions.Multiline)]
    private static partial Regex MistakePattern();
}
