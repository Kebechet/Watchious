using System.Xml.Linq;
using Shouldly;
using Watchious.Doctor.Glance;
using Watchious.Glance;
using Xunit;

namespace Watchious.Core.Tests;

// What the build writes for the watches from the project's WatchiousComplication and WatchiousGlanceCard items: src/Watchious.Glance/build
// and src/Watchious.Doctor/Glance.
public sealed class GlanceFilesTests : IDisposable
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-glance-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void WearOS_GetsAServiceWithAClassAndTexts()
    {
        // Act
        Write("Wear OS",
            "complication=steps\t\tShortText+RangedValue\tSteps & floors\tYour day.\tWalk\t\t\t\t6,240\t0.6",
            "complication=steps\tsk\t\tKroky \"dnes\"\tTvoj deň.\t\t\t\t\t6 240\t");

        // Assert
        var services = Read("services.xml");
        var application = XElement.Parse($"<services xmlns:android=\"{Android}\">{services}</services>");
        application.Elements("receiver").Single().Attribute(Android + "process")!.Value.ShouldBe(":glance");
        var service = application.Elements("service").Single();
        service.Attribute(Android + "name")!.Value.ShouldBe("com.kebechet.watchious.glance.Complication_steps");
        service.Attribute(Android + "process")!.Value.ShouldBe(":glance");
        service.Attribute(Android + "label")!.Value.ShouldBe("@string/watchious_complication_steps_title");
        service.Attribute(Android + "icon")!.Value.ShouldBe("@drawable/watchious_notification_icon");
        service.Attribute(Android + "permission")!.Value.ShouldBe("com.google.android.wearable.permission.BIND_COMPLICATION_PROVIDER");
        services.ShouldContain("""SUPPORTED_TYPES" android:value="SHORT_TEXT,RANGED_VALUE" """);
        Read("java/com/kebechet/watchious/glance/Complication_steps.java").ShouldContain("super(\"steps\");");
        ReadText("values", "complication_steps_title").ShouldBe("\"Steps & floors\"");
        ReadText("values-b+sk", "complication_steps_title").ShouldBe("\"Kroky \\\"dnes\\\"\"");
    }

    [Fact]
    public void WearOS_GetsATileForACard_AlsoBesideAComplicationWithItsId()
    {
        // Act
        Write("Wear OS",
            "complication=steps\t\tShortText\tSteps",
            "card=steps\t\t\tSteps today\tYour steps.\tWalk\t\t\t\t6,240\t0.6",
            "card=steps\tsk\t\tKroky dnes",
            "card=week\t\t\tWeek\t\t\t\t\tlogo\t\t\tweek_preview");

        // Assert
        var application = XElement.Parse($"<services xmlns:android=\"{Android}\">{Read("services.xml")}</services>");
        application.Elements("service").Select(service => service.Attribute(Android + "name")!.Value.Split('.')[^1])
            .ShouldBe(["Complication_steps", "Card_steps", "Card_week"]);
        var steps = application.Elements("service").ElementAt(1);
        steps.Attribute(Android + "process")!.Value.ShouldBe(":glance");
        steps.Attribute(Android + "label")!.Value.ShouldBe("@string/watchious_card_steps_title");
        steps.Attribute(Android + "description")!.Value.ShouldBe("@string/watchious_card_steps_description");
        steps.Attribute(Android + "permission")!.Value.ShouldBe("com.google.android.wearable.permission.BIND_TILE_PROVIDER");
        steps.Descendants("action").Single().Attribute(Android + "name")!.Value.ShouldBe("androidx.wear.tiles.action.BIND_TILE_PROVIDER");
        steps.Element("meta-data")!.Attribute(Android + "resource")!.Value.ShouldBe("@drawable/watchious_card_steps_preview");
        var week = application.Elements("service").Last();
        week.Attribute(Android + "icon")!.Value.ShouldBe("@drawable/logo");
        week.Element("meta-data")!.Attribute(Android + "resource")!.Value.ShouldBe("@drawable/week_preview");
        Read("java/com/kebechet/watchious/glance/Card_steps.java").ShouldContain("class Card_steps extends WatchiousCardService");
        ReadText("values", "complication_steps_title").ShouldBe("\"Steps\"");
        ReadText("values", "card_steps_title").ShouldBe("\"Steps today\"");
        ReadText("values", "card_steps_description").ShouldBe("\"Your steps.\"");
        ReadText("values", "card_week_description").ShouldBe("\"Week\"");
        ReadText("values-b+sk", "card_steps_title").ShouldBe("\"Kroky dnes\"");
        ReadText("values-b+sk", "card_steps_description").ShouldBe("\"Your steps.\"");
    }

    [Fact]
    public void WearOS_ListsThePicturesOfItsTiles_OneForEachLanguageWithTextsOfItsOwn()
    {
        // Act
        Write("Wear OS",
            "complication=steps\t\tShortText\tSteps",
            "card=steps\t\t\tSteps today\tYour steps.\tWalk\tfigure.walk\tDirectionsWalk\tlogo\t6,240\t0.6",
            "card=steps\tsk\t\tKroky dnes",
            "card=steps\tpt-BR\t\tSteps today\tSeus passos.",
            "card=week\t\t\tWeek\t\t\t\t\tlogo\t\t\tweek_preview");

        // Assert
        Read("tiles.txt").ShouldBe(
            "drawable-nodpi/watchious_card_steps_preview.png\tSteps today\t6,240\t0.6\tWalk\tDirectionsWalk\tlogo\n"
            + "drawable-b+sk-nodpi/watchious_card_steps_preview.png\tKroky dnes\t6,240\t0.6\tWalk\tDirectionsWalk\tlogo\n");
    }

    [Fact]
    public void Preview_IsAnEntryThatTheWatchReads()
    {
        // Act
        Write("Wear OS", "complication=steps\t\tShortText+RangedValue\tSteps\t\tWalk\tfigure.walk\tDirectionsWalk\tsteps\t6,240\t0.6", "complication=steps\tsk\t\tKroky\t\t\t\t\t\t6 240\t");

        // Assert
        var preview = ReadPreview("values");
        preview.Text.Text.ShouldBe("6,240");
        preview.Title!.Text.ShouldBe("Steps");
        preview.Value.ShouldBe(0.6);
        preview.Through.ShouldBe(1);
        preview.Icon.ShouldBe("Walk");
        preview.AppleSymbol.ShouldBe("figure.walk");
        preview.MaterialIcon.ShouldBe("DirectionsWalk");
        preview.Image.ShouldBe("steps");
        var translated = ReadPreview("values-b+sk");
        translated.Text.Text.ShouldBe("6 240");
        translated.Title!.Text.ShouldBe("Kroky");
        translated.Icon.ShouldBe("Walk");
    }

    [Fact]
    public void WatchOS_GetsAWidgetForEach_InBundlesThatSwiftUITakes()
    {
        // Act
        Write("watchOS", [.. Enumerable.Range(1, 20).Select(number => $"complication=c{number}\t\tShortText+GoalProgress\tNumber {number}")]);

        // Assert
        var swift = Read("GlanceBundle.swift");
        swift.Split("@main").Length.ShouldBe(2);
        swift.ShouldContain("let glanceAppGroup = \"group.com.example.app\"");
        swift.ShouldContain("""
            struct GlanceBundle2: WidgetBundle {
                var body: some Widget {
                    Complication_c10()
            """.ReplaceLineEndings("\n"));
        swift.ShouldContain("        Complication_c18()\n        GlanceBundle3().body\n    }");
        swift.ShouldContain("        Complication_c19()\n        Complication_c20()\n    }");
        swift.ShouldContain("makeComplication(\"c20\", types: [.shortText, .goalProgress])");
    }

    [Fact]
    public void WatchOS_GetsTheAppGroupAndTheTextsOfEachLanguage()
    {
        // Act
        Write("watchOS",
            "complication=steps\t\tShortText\tSteps\tYour steps < 10,000.\tWalk", "complication=steps\tpt-BR\t\tPassos\t",
            "card=steps\t\t\tSteps today\t\tWalk\t\t\t\t6,240\t0.6", "card=week\t\t\tWeek\t\t\t\t\t\tThree workouts");

        // Assert
        ReadPropertyList("Entitlements.plist")["com.apple.security.application-groups"].ShouldBe("group.com.example.app");
        ReadPropertyList("Info.plist")["CFBundleDevelopmentRegion"].ShouldBe("en");
        var english = ReadPropertyList("en.lproj/Localizable.strings");
        english["complications.steps.title"].ShouldBe("Steps");
        english["complications.steps.description"].ShouldBe("Your steps < 10,000.");
        ComplicationData.Read(english["complications.steps.preview"])!.Entries.Single().Icon.ShouldBe("Walk");
        english["cards.steps.title"].ShouldBe("Steps today");
        english["cards.steps.description"].ShouldBe("Steps today");
        var steps = GlanceCardData.Read(english["cards.steps.preview"])!.Entries.Single();
        steps.Title.Text.ShouldBe("Steps today");
        steps.ValueText!.Text.ShouldBe("6,240");
        steps.Value.ShouldBe(0.6);
        steps.Through.ShouldBe(1);
        var week = GlanceCardData.Read(english["cards.week.preview"])!.Entries.Single();
        week.Body!.Text.ShouldBe("Three workouts");
        week.Value.ShouldBeNull();
        Read("GlanceBundle.swift").ShouldContain("makeCard(\"week\")");
        var portuguese = ReadPropertyList("pt-BR.lproj/Localizable.strings");
        portuguese["complications.steps.title"].ShouldBe("Passos");
        portuguese["complications.steps.description"].ShouldBe("Your steps < 10,000.");
    }

    [Fact]
    public void WatchOS_LetsTheWidgetsKnowThePlace_OnlyWhenACardUsesIt()
    {
        // Act
        Write("watchOS", "card=shop\t\t\tShopping");
        var without = ReadPropertyList("Info.plist");
        Write("watchOS", "card=shop\t\t\tShopping", "uses-location=true");
        var with = ReadPropertyList("Info.plist");

        // Assert
        without.ShouldNotContainKey("NSWidgetWantsLocation");
        with.ShouldContainKey("NSWidgetWantsLocation");
        with["CFBundleDevelopmentRegion"].ShouldBe("en");
        Read("Info.plist").ShouldContain("    <key>NSWidgetWantsLocation</key>\n    <true/>\n</dict>");
    }

    [Fact]
    public void NextBuild_WritesOnlyWhatChanged_AndDeletesTheRest()
    {
        // Arrange
        Write("Wear OS", "complication=steps\t\tShortText\tSteps", "complication=heart\t\tIcon\tHeart\t\tHeart");
        var kept = Path.Combine(_folder, "java/com/kebechet/watchious/glance/Complication_steps.java");
        var time = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(kept, time);

        // Act
        Write("Wear OS", "complication=steps\t\tShortText\tSteps");

        // Assert
        File.GetLastWriteTimeUtc(kept).ShouldBe(time);
        Directory.GetFiles(_folder, "*.java", SearchOption.AllDirectories).Select(Path.GetFileName).ShouldBe(["Complication_steps.java"]);
        Read("services.xml").ShouldNotContain("heart");
    }

    [Fact]
    public async Task Build_TellsTheAppItsComplicationsItsCardsAndTheirGroup()
    {
        // Act
        var (exitCode, output) = await ReadProjectAsync("""
            <WatchiousComplication Include="steps" Title="Steps" Types="ShortText; RangedValue;" />
            <WatchiousComplication Include="steps" Title="Kroky" Language="sk" />
            <WatchiousComplication Include="heart_rate" Title="Heart rate" Types="Icon" />
            <WatchiousGlanceCard Include="steps" Title="Steps" />
            <WatchiousGlanceCard Include="steps" Title="Kroky" Language="sk" />
            <WatchiousGlanceCard Include="week" Title="Week" />
            """);

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("[Watchious.Complications=steps:ShortText+RangedValue,heart_rate:Icon]");
        output.ShouldContain("[Watchious.GlanceCards=steps,week]");
        output.ShouldContain("[Watchious.AppGroup=group.com.example.app]");
        output.ShouldContain("[group group.com.example.app]");
        output.ShouldContain("/watchious-glance/Glance/]");
        var declarations = ComplicationDeclaration.Read("steps:ShortText+RangedValue,heart_rate:Icon")!;
        declarations.Select(declaration => declaration.Id).ShouldBe(["steps", "heart_rate"]);
        declarations[0].Types.ShouldBe([ComplicationType.ShortText, ComplicationType.RangedValue]);
    }

    [Theory]
    [InlineData("""<WatchiousComplication Include="Steps" Title="Steps" Types="ShortText" />""", "has only small letters, digits and _, and starts with a letter, not Steps.")]
    [InlineData("""<WatchiousComplication Include="steps" Title="Steps" Types="ShortText;Text" />""", "the Types of the WatchiousComplication steps must be one or more of ShortText, LongText, RangedValue, GoalProgress and Icon")]
    [InlineData("""<WatchiousComplication Include="steps" Title="Steps" />""", "the Types of the WatchiousComplication steps must be")]
    [InlineData("""<WatchiousComplication Include="steps" Types="Icon" />""", "the WatchiousComplication steps needs a Title")]
    [InlineData("""<WatchiousComplication Include="steps;steps" Title="Steps" Types="Icon" />""", "two items have the same id: WatchiousComplication steps, WatchiousComplication steps.")]
    [InlineData("""<WatchiousComplication Include="steps" Title="Kroky" Language="sk" />""", "the WatchiousComplication steps has only texts for a Language.")]
    [InlineData("""<WatchiousGlanceCard Include="steps-today" Title="Steps" />""", "starts with a letter, not steps-today.")]
    [InlineData("""<WatchiousGlanceCard Include="steps" />""", "the WatchiousGlanceCard steps needs a Title")]
    [InlineData("""<WatchiousGlanceCard Include="steps" Title="Steps" PreviewValue="0,6" />""", "the PreviewValue of the WatchiousGlanceCard steps must be from 0 to 1, such as 0.6.")]
    [InlineData("""<WatchiousComplication Include="steps" Title="Steps" Types="RangedValue" PreviewValue="60" />""", "the PreviewValue of the WatchiousComplication steps must be")]
    [InlineData("""<WatchiousGlanceCard Include="steps;steps" Title="Steps" />""", "two items have the same id: WatchiousGlanceCard steps, WatchiousGlanceCard steps.")]
    [InlineData("""<WatchiousComplication Include="steps" Title="Steps" Types="Icon" /><WatchiousGlanceCard Include="steps" Title="Kroky" Language="sk" />""", "the WatchiousGlanceCard steps has only texts for a Language.")]
    public async Task WrongItem_FailsTheBuild(string item, string problem)
    {
        // Act
        var (exitCode, output) = await ReadProjectAsync(item);

        // Assert
        exitCode.ShouldNotBe(0);
        output.ShouldContain("error WATCHIOUS041: Watchious: ");
        output.ShouldContain(problem);
    }

    [Theory]
    [InlineData("android.app.Application", true)]
    [InlineData("crc64.MainApplication", false)]
    public async Task Services_HaveAProcessOfTheirOwn_WithoutAnApplicationClassOfTheApp(string applicationClass, bool hasProcess)
    {
        // Arrange
        Write("Wear OS", "card=steps\t\t\tSteps\t\t\t\t\t\t\t");
        var project = Path.Combine(_folder, "App.proj");
        Directory.CreateDirectory(Path.Combine(_folder, "obj"));
        File.WriteAllText(Path.Combine(_folder, "obj", "AndroidManifest.xml"),
            $"<manifest xmlns:android=\"{Android}\"><application android:name=\"{applicationClass}\" /></manifest>");
        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
                <_WatchiousDeclarationPlatform>Wear OS</_WatchiousDeclarationPlatform>
              </PropertyGroup>
              <ItemGroup><WatchiousGlanceCard Include="steps" Title="Steps" /></ItemGroup>
              <Import Project="{Targets}" />
              <PropertyGroup><_WatchiousGlanceDirectory>{_folder}/</_WatchiousGlanceDirectory></PropertyGroup>
              <Target Name="_WatchiousAddGlanceClasses" />
              <Target Name="Read" DependsOnTargets="_WatchiousAddGlanceServices">
                <Message Importance="high" Text="$(_WatchiousManifestApplication)" />
              </Target>
            </Project>
            """);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "Read");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("com.kebechet.watchious.glance.Card_steps");
        output.ShouldContain("com.kebechet.watchious.glance.WatchiousGlanceUpdates");
        output.Contains("android:process").ShouldBe(hasProcess);
    }

    private static string Targets =>
        Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Glance", "build", "Kebechet.Watchious.Glance.targets");

    private Task<(int ExitCode, string Output)> ReadProjectAsync(string items)
    {
        var project = Path.Combine(_folder, "App.proj");
        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup>
                <ApplicationId>com.example.app</ApplicationId>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
                <_WatchiousDeclarationPlatform>watchOS</_WatchiousDeclarationPlatform>
              </PropertyGroup>
              <ItemGroup>{items}</ItemGroup>
              <Import Project="{Targets}" />
              <Target Name="Read" DependsOnTargets="_WatchiousReadGlance">
                <Message Importance="high" Text="[%(RuntimeHostConfigurationOption.Identity)=%(RuntimeHostConfigurationOption.Value)]" />
                <Message Importance="high" Text="[group @(WatchiousAppGroup)]" />
                <Message Importance="high" Text="[extension @(WatchiousWatchOSExtension)]" />
              </Target>
            </Project>
            """);
        return MSBuildRun.StartAsync(project, "Read");
    }

    private void Write(string platform, params string[] items)
    {
        var settings = Path.Combine(Directory.CreateTempSubdirectory("watchious-glance-settings-").FullName, "glance.settings");
        try
        {
            File.WriteAllLines(settings,
            [
                $"platform={platform}", $"output={_folder}", "neutral-language=en", "app-group=group.com.example.app", "app-icon=watchious_notification_icon",
                .. items,
            ]);
            GlanceCommand.Run(GlanceSettings.Read(settings), TextWriter.Null).ShouldBe(0);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(settings)!, recursive: true);
        }
    }

    private string Read(string file)
    {
        return File.ReadAllText(Path.Combine(_folder, file));
    }

    private string ReadText(string folder, string name)
    {
        return XDocument.Load(Path.Combine(_folder, "res", folder, "watchious_glance.xml")).Root!.Elements("string")
            .Single(text => text.Attribute("name")!.Value == $"watchious_{name}").Value;
    }

    // As Android reads it: without the quotes around it, and without its escapes.
    private ComplicationDataEntry ReadPreview(string folder)
    {
        var text = ReadText(folder, "complication_steps_preview")[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\");
        return ComplicationData.Read(text)!.Entries.Single();
    }

    // Each value as a text, also that of a list with one.
    private Dictionary<string, string> ReadPropertyList(string file)
    {
        var values = XDocument.Load(Path.Combine(_folder, file), LoadOptions.None).Root!.Element("dict")!.Elements().ToList();
        return values.Chunk(2).ToDictionary(pair => pair[0].Value, pair => pair[1].Value.Trim());
    }
}
