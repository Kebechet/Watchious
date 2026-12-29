using System.Net;
using System.Xml.Linq;
using Shouldly;
using Watchious.Doctor;
using Watchious.Doctor.WatchFace;
using Xunit;

namespace Watchious.Core.Tests;

// What the build makes of the project's WatchiousWatchFace: src/Watchious.Doctor/WatchFace.
public sealed class WatchFaceToolTests : IDisposable
{
    private const string Accepted = "Validation is successful\nNo failing checks detected, generated token: abc/1=:MS4wLjA=\n";
    private const string Face = """
        <?xml version="1.0" encoding="utf-8"?>
        <WatchFace width="450" height="450">
          <Scene>
            <ComplicationSlot slotId="0">
              <DefaultProviderPolicy primaryProvider="steps" primaryProviderType="RANGED_VALUE" secondaryProvider="heart"
                                     defaultSystemProvider="STEP_COUNT" defaultSystemProviderType="SHORT_TEXT" />
            </ComplicationSlot>
            <ComplicationSlot slotId="1">
              <DefaultProviderPolicy primaryProvider="com.other/com.other.Weather" primaryProviderType="LONG_TEXT" defaultSystemProvider="DATE" />
            </ComplicationSlot>
          </Scene>
        </WatchFace>
        """;

    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-face-").FullName;
    private readonly FakeTools _tools = new();
    private readonly StringWriter _output = new();

    public WatchFaceToolTests()
    {
        WriteSource("raw/watchface.xml", Face);
        WriteSource("drawable/preview.png", "a picture");
    }

    private string Output => Path.Combine(_folder, "out");

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Face_BecomesAnApp_WithoutCode()
    {
        // Act
        var exitCode = await RunAsync();

        // Assert
        exitCode.ShouldBe(0, _output.ToString());
        _output.ToString().ShouldBeEmpty();
        var manifest = XDocument.Parse(ReadFile("AndroidManifest.xml")).Root!;
        manifest.Attribute("package")!.Value.ShouldBe("com.example.app.watchfacepush.watchious");
        manifest.Attribute(Android + "versionCode")!.Value.ShouldBe("7");
        manifest.Attribute(Android + "versionName")!.Value.ShouldBe("1.2 \"beta\"");
        manifest.Element("uses-sdk")!.Attribute(Android + "minSdkVersion")!.Value.ShouldBe("36");
        var application = manifest.Element("application")!;
        application.Attribute(Android + "hasCode")!.Value.ShouldBe("false");
        application.Elements("property").First().Attribute(Android + "value")!.Value.ShouldBe("4");
        ReadFile("res/drawable/preview.png").ShouldBe("a picture");
        ReadFile("res/values/watchious_watch_face.xml").ShouldContain(">&quot;Today&apos;s&quot;</string>");
        ReadFile("res/values-b+sk/watchious_watch_face.xml").ShouldContain(">&quot;Dnes&quot;</string>");
    }

    [Theory]
    [InlineData(1, "33")]
    [InlineData(5, "37")]
    public async Task FormatVersion_SetsTheFirstAndroid_ThatInstallsTheFace(int version, string android)
    {
        // Act
        await RunAsync($"format-version={version}");

        // Assert
        var manifest = XDocument.Parse(ReadFile("AndroidManifest.xml")).Root!;
        manifest.Element("uses-sdk")!.Attribute(Android + "minSdkVersion")!.Value.ShouldBe(android);
        manifest.Descendants("property").First().Attribute(Android + "value")!.Value.ShouldBe($"{version}");
    }

    [Fact]
    public async Task ComplicationOfTheApp_IsNamedByItsId_AndAnotherAppsStays()
    {
        // Act
        await RunAsync();

        // Assert
        var policies = XDocument.Parse(ReadFile("res/raw/watchface.xml")).Descendants("DefaultProviderPolicy").ToList();
        policies[0].Attribute("primaryProvider")!.Value.ShouldBe("com.example.app/com.kebechet.watchious.glance.Complication_steps");
        policies[0].Attribute("secondaryProvider")!.Value.ShouldBe("com.example.app/com.kebechet.watchious.glance.Complication_heart");
        policies[1].Attribute("primaryProvider")!.Value.ShouldBe("com.other/com.other.Weather");
    }

    [Theory]
    [InlineData("""primaryProvider="steps" """, """primaryProvider="step" """, "the primaryProvider \"step\" isn't a WatchiousComplication of the app's project. It has steps, heart.")]
    [InlineData("secondaryProvider=\"heart\"", "secondaryProvider=\"pulse\"", "the secondaryProvider \"pulse\" isn't a WatchiousComplication of the app's project.")]
    [InlineData("RANGED_VALUE", "LONG_TEXT", "the complication \"steps\" has no type LONG_TEXT, so the face would show another one in its place. Its Types in the project are SHORT_TEXT, RANGED_VALUE here.")]
    [InlineData("secondaryProvider=\"heart\"", "secondaryProvider=\"heart\" secondaryProviderType=\"SHORT_TEXT\"", "Its Types in the project are MONOCHROMATIC_IMAGE here.")]
    public async Task ComplicationThatTheAppDoesNotHave_IsAnError_AtItsLine(string old, string changed, string problem)
    {
        // Arrange
        WriteSource("raw/watchface.xml", Face.Replace(old, changed));

        // Act
        var exitCode = await RunAsync();

        // Assert
        exitCode.ShouldBe(1);
        _output.ToString().ShouldStartWith($"{SourceOf("raw/watchface.xml")}(5) : error WATCHIOUS047: Watchious: ");
        _output.ToString().ShouldContain(problem);
        _output.ToString().ShouldEndWith($" (https://example.com/047){Environment.NewLine}");
        _tools.Started.ShouldBeEmpty();
    }

    [Fact]
    public async Task ComplicationInAnAppWithoutOne_IsAnError()
    {
        // Act
        var exitCode = await RunAsync("complication=", "complication=");

        // Assert
        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain("the primaryProvider \"steps\" isn't a WatchiousComplication of the app's project. It has none.");
    }

    [Fact]
    public async Task BrokenXml_IsAnError_AtItsLine()
    {
        // Arrange
        WriteSource("raw/watchface.xml", Face.Replace("</Scene>", "</Scen>"));

        // Act
        var exitCode = await RunAsync();

        // Assert
        exitCode.ShouldBe(1);
        _output.ToString().ShouldStartWith($"{SourceOf("raw/watchface.xml")}(11) : error WATCHIOUS047: ");
    }

    [Fact]
    public async Task FolderWithoutTheFace_AndOneWithoutAPicture_AreErrors()
    {
        // Arrange
        File.Delete(SourceOf("drawable/preview.png"));

        // Act
        var withoutPicture = await RunAsync();
        File.Delete(SourceOf("raw/watchface.xml"));
        var withoutFace = await RunAsync();

        // Assert
        withoutPicture.ShouldBe(1);
        withoutFace.ShouldBe(1);
        var lines = _output.ToString().Split(Environment.NewLine);
        lines[0].ShouldStartWith("App.csproj : error WATCHIOUS047: Watchious: the WatchiousWatchFace needs a picture of the face");
        lines[1].ShouldStartWith("App.csproj : error WATCHIOUS047: Watchious: the WatchiousWatchFace needs the file raw/watchface.xml");
    }

    [Fact]
    public async Task Info_IsWritten_UnlessTheAppHasItsOwn()
    {
        // Act
        await RunAsync();
        var editable = ReadFile("res/xml/watch_face_info.xml");
        WriteSource("raw/watchface.xml", "<WatchFace><Scene /></WatchFace>");
        await RunAsync();
        var fixedFace = ReadFile("res/xml/watch_face_info.xml");
        WriteSource("xml/watch_face_info.xml", "<WatchFaceInfo />");
        File.Delete(SourceOf("drawable/preview.png"));
        var exitCode = await RunAsync();

        // Assert
        editable.ShouldContain("""<Preview value="@drawable/preview" />""");
        editable.ShouldContain("""<Editable value="true" />""");
        fixedFace.ShouldContain("""<Editable value="false" />""");
        exitCode.ShouldBe(0, _output.ToString());
        ReadFile("res/xml/watch_face_info.xml").ShouldBe("<WatchFaceInfo />");
    }

    [Fact]
    public async Task HiddenFile_StaysOut()
    {
        // Arrange
        WriteSource("drawable/.DS_Store", "of the Finder");

        // Act
        var exitCode = await RunAsync();

        // Assert
        exitCode.ShouldBe(0, _output.ToString());
        File.Exists(Path.Combine(Output, "files", "res", "drawable", ".DS_Store")).ShouldBeFalse();
    }

    // WatchiousWatchFace.java updates the face on the watch when they differ.
    [Fact]
    public async Task Fingerprint_IsInBothManifests_AndChangesWithTheFaceOnly()
    {
        // Act
        await RunAsync();
        var first = ReadFingerprint();
        await RunAsync("version-code=8");
        var nextVersion = ReadFingerprint();
        await RunAsync("format-version=5");
        var otherFormat = ReadFingerprint();
        WriteSource("raw/watchface.xml", Face.Replace("450", "400"));
        await RunAsync();
        var otherFace = ReadFingerprint();
        WriteSource("raw/watchface.xml", Face);
        WriteSource("drawable/preview.png", "another one");
        await RunAsync();
        var otherPicture = ReadFingerprint();

        // Assert
        first.ShouldMatch("^f[0-9a-f]{16}$");
        nextVersion.ShouldBe(first);
        new[] { first, otherFormat, otherFace, otherPicture }.Distinct().Count().ShouldBe(4);
    }

    [Fact]
    public async Task Tools_BuildSignAndCheckTheFace_WithTheAppsKey()
    {
        // Act
        var exitCode = await RunAsync();

        // Assert
        exitCode.ShouldBe(0, _output.ToString());
        _tools.Started.Select(command => command.FileName).ShouldBe(["aapt2", "aapt2", "zipalign", "java", "java"]);
        _tools.Started[1].Arguments.ShouldContain("android.jar");
        var signing = string.Join(' ', _tools.Started[3].Arguments);
        signing.ShouldStartWith("-jar apksigner.jar sign --ks app.keystore --ks-key-alias upload --ks-pass env:WATCHIOUS_KEY_STORE_PASS --key-pass env:WATCHIOUS_KEY_PASS");
        string.Join(' ', _tools.Started[4].Arguments).ShouldBe($"-jar validator.jar --apk_path={Path.Combine(Output, "work", "signed.apk")} --package_name=com.example.app");
        (await File.ReadAllTextAsync(Path.Combine(Output, "default_watchface.apk"), TestContext.Current.CancellationToken)).ShouldBe("signed.apk");
        var app = XElement.Parse($"""<application xmlns:android="{Android}">{ReadAppManifest()}</application>""");
        app.Elements("meta-data").First().Attribute(Android + "value")!.Value.ShouldBe("abc/1=:MS4wLjA=");
        app.Element("receiver")!.Attribute(Android + "process")!.Value.ShouldBe(":glance");
        app.Element("provider")!.Attribute(Android + "authorities")!.Value.ShouldBe("com.example.app.watchious.watchface");
    }

    // Both are ways that .NET for Android's own password properties have.
    [Theory]
    [InlineData("env:MY_PASSWORD")]
    [InlineData("file:password.txt")]
    public async Task PasswordOfTheAppsKey_InAVariableOrAFile_StaysThere(string password)
    {
        // Arrange
        Environment.SetEnvironmentVariable(WatchFaceCommand.StorePasswordVariable, password);
        try
        {
            // Act
            await RunAsync();
        }
        finally
        {
            Environment.SetEnvironmentVariable(WatchFaceCommand.StorePasswordVariable, null);
        }

        // Assert
        string.Join(' ', _tools.Started[3].Arguments).ShouldContain($" --ks-pass {password} --key-pass env:WATCHIOUS_KEY_PASS ");
    }

    // With an exit code of 0 for all of them.
    [Theory]
    [InlineData("SEVERE: Could not validate xml: Invalid content was found starting with element 'DigitalClok'.\nFailed check: CheckFailure{name=Format, category=X, failureMessage=The content of the watchface definition files does not match the format}\n",
        "Google's validator refuses the watch face: Could not validate xml: Invalid content was found starting with element 'DigitalClok'.")]
    [InlineData("Failed check: CheckFailure{name=Package, category=X, failureMessage=The package name is wrong}\n", "Google's validator refuses the watch face: The package name is wrong")]
    [InlineData("Something else\n", "Google's validator for watch faces failed: Something else")]
    public async Task RefusedFace_IsAnError_AndLeavesNothingToInstall(string answer, string problem)
    {
        // Arrange
        _tools.Validator = answer;

        // Act
        var exitCode = await RunAsync();

        // Assert
        exitCode.ShouldBe(1);
        _output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).ShouldHaveSingleItem().ShouldContain($": error WATCHIOUS047: Watchious: {problem} (");
        File.Exists(Path.Combine(Output, "default_watchface.apk")).ShouldBeFalse();
        File.Exists(Path.Combine(Output, "app-manifest.xml")).ShouldBeFalse();
    }

    [Fact]
    public async Task ErrorOfAapt2_NamesTheAppsOwnFile()
    {
        // Arrange
        _tools.Aapt2Error = $"{Path.Combine(Output, "files", "res", "values", "strings.xml")}:4: error: unclosed string.\nsomething else\n";

        // Act
        var exitCode = await RunAsync();

        // Assert
        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain($"aapt2 can't build the watch face: {Path.Combine(_folder, "Face", "values", "strings.xml")}:4: error: unclosed string.");
        _output.ToString().ShouldNotContain("something else");
        _tools.Started.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Validator_IsDownloadedWithoutOneOfTheApp_AndAnotherFileIsRefused()
    {
        // Arrange
        var server = new FakeServer(HttpStatusCode.OK, "not Google's file");

        // Act
        var exitCode = await RunAsync(server, "validator=");

        // Assert
        exitCode.ShouldBe(1);
        server.Asked.ShouldBe("https://dl.google.com/android/maven2/com/google/android/wearable/watchface/validator/validator-push-cli/1.1.0-alpha01/validator-push-cli-1.1.0-alpha01.jar");
        _output.ToString().ShouldContain("isn't the file that Watchious knows. Try again, or give the build a copy with the property WatchiousWatchFaceValidator.");
        Directory.Exists(Path.Combine(_folder, "validators")).ShouldBeFalse();
    }

    [Fact]
    public async Task Validator_ThatCannotBeDownloaded_IsAnError()
    {
        // Act
        var exitCode = await RunAsync(new FakeServer(HttpStatusCode.NotFound, string.Empty), "validator=");

        // Assert
        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain("App.csproj : error WATCHIOUS047: Watchious: Google's validator for watch faces can't be downloaded: ");
    }

    [Fact]
    public async Task Validator_IsDownloadedOnce()
    {
        // Arrange
        var jar = Path.Combine(_folder, "validators", "validator-push-cli-1.1.0-alpha01.jar");
        Directory.CreateDirectory(Path.GetDirectoryName(jar)!);
        await File.WriteAllTextAsync(jar, "from before", TestContext.Current.CancellationToken);
        var server = new FakeServer(HttpStatusCode.NotFound, string.Empty);

        // Act
        var exitCode = await RunAsync(server, "validator=");

        // Assert
        exitCode.ShouldBe(0, _output.ToString());
        server.Asked.ShouldBeNull();
        _tools.Started[4].Arguments[1].ShouldBe(jar);
    }

    private Task<int> RunAsync(params string[] changes)
    {
        return RunAsync(new FakeServer(HttpStatusCode.NotFound, string.Empty), changes);
    }

    private async Task<int> RunAsync(HttpMessageHandler server, params string[] changes)
    {
        List<string> lines =
        [
            "project=App.csproj",
            "help-link=https://example.com/",
            $"folder={Path.Combine(_folder, "Face")}",
            $"output={Output}",
            "app-package=com.example.app",
            "version-code=7",
            "version-name=1.2 \"beta\"",
            "format-version=4",
            "neutral-language=en",
            "title=Today's",
            "title=Dnes\tsk",
            "complication=steps\t\tShortText+RangedValue",
            "complication=heart\t\tIcon",
            "aapt2=aapt2",
            "platform-jar=android.jar",
            "zipalign=zipalign",
            "java=java",
            "apksigner=apksigner.jar",
            "key-store=app.keystore",
            "key-alias=upload",
            "validator=validator.jar",
        ];
        foreach (var change in changes)
        {
            var index = lines.FindIndex(line => line.StartsWith(change[..(change.IndexOf('=') + 1)], StringComparison.Ordinal) && !line.EndsWith('='));
            lines[index] = change;
        }

        var path = Path.Combine(_folder, "face.settings");
        await File.WriteAllLinesAsync(path, lines.Where(line => !line.EndsWith('=')), TestContext.Current.CancellationToken);
        _tools.Started.Clear();
        var command = new WatchFaceCommand(_tools, new WatchFaceValidator(server, Path.Combine(_folder, "validators")), WatchFaceSettings.Read(path), _output);
        return await command.RunAsync(TestContext.Current.CancellationToken);
    }

    private string SourceOf(string name)
    {
        return Path.Combine(_folder, "Face", Path.Combine(name.Split('/')));
    }

    private void WriteSource(string name, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SourceOf(name))!);
        File.WriteAllText(SourceOf(name), content);
    }

    private string ReadFile(string name)
    {
        return File.ReadAllText(Path.Combine(Output, "files", name));
    }

    private string ReadAppManifest()
    {
        return File.ReadAllText(Path.Combine(Output, "app-manifest.xml"));
    }

    private string ReadFingerprint()
    {
        var face = XDocument.Parse(ReadFile("AndroidManifest.xml")).Descendants("property")
            .Single(property => property.Attribute(Android + "name")!.Value == "com.kebechet.watchious.watch_face").Attribute(Android + "value")!.Value;
        ReadAppManifest().ShouldContain($"""<meta-data android:name="com.kebechet.watchious.watch_face" android:value="{face}" />""");
        return face;
    }

    private sealed class FakeTools : ICommandRunner
    {
        public List<Command> Started { get; } = [];

        public string Validator { get; set; } = Accepted;

        public string? Aapt2Error { get; set; }

        public async Task<CommandResult> RunAsync(Command command, TimeSpan timeout)
        {
            Started.Add(command);
            if (command.FileName == "aapt2" && Aapt2Error is not null)
            {
                return new CommandResult(1, string.Empty, Aapt2Error);
            }

            if (command.Arguments.Any(argument => argument.StartsWith("--apk_path", StringComparison.Ordinal)))
            {
                return new CommandResult(0, Validator, string.Empty);
            }

            var signed = command.Arguments.FirstOrDefault(argument => argument.EndsWith("signed.apk", StringComparison.Ordinal));
            if (signed is not null)
            {
                await File.WriteAllTextAsync(signed, "signed.apk");
            }

            return new CommandResult(0, string.Empty, string.Empty);
        }
    }

    private sealed class FakeServer(HttpStatusCode status, string content) : HttpMessageHandler
    {
        public string? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri!.ToString();
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(content) });
        }
    }
}
