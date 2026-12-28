using System.Xml.Linq;
using Shouldly;
using Watchious.Doctor.Glance;
using Xunit;

namespace Watchious.Core.Tests;

// What the build writes for an Apple Watch from the project's WatchiousControlWidget items: src/Watchious.Glance/build and
// src/Watchious.Doctor/Glance.
public sealed class ControlFilesTests : IDisposable
{
    private const string AddTap = "app-intent=add_tap\t\tAdd a tap\tAdds a tap.\tAdd a tap in {app}\tPlus";

    private static readonly string Symbols = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "platforms", "watchOS", "Host", "Symbols.swift");

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-controls-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Route_IsAButton_WhoseIntentOpensThePageInTheApp()
    {
        // Act
        var problems = Write("control=week\t\t The \"week\" \tShows it.\tCalendar\t\t\t\t/week/\"1\"");

        // Assert
        problems.ShouldBeEmpty();
        var extension = Read("Glance/Controls.swift");
        extension.ShouldContain("""
            struct Control_week: ControlWidget {
                var body: some ControlWidgetConfiguration {
                    makeControlButton(
                        kind: "controls.week",
                        title: LocalizedStringResource("controls.week.title", defaultValue: "The \"week\""),
                        description: LocalizedStringResource("controls.week.description", defaultValue: "Shows it."),
                        symbol: "calendar",
                        action: ControlIntent_week())
                }
            }
            """.ReplaceLineEndings("\n"));
        const string Intent = """
            struct ControlIntent_week: AppIntent {
                static let persistentIdentifier = "ControlIntent_week"
                static let title = LocalizedStringResource("controls.week.title", defaultValue: "The \"week\"")
                static let isDiscoverable = false
                static let supportedModes: IntentModes = .foreground(.immediate)
                static let allowedExecutionTargets: IntentExecutionTargets = .main

                func perform() async throws -> some IntentResult {

            """;
        extension.ShouldContain($"{Intent}        return .result()\n    }}\n}}".ReplaceLineEndings("\n"));
        Read("controls/ControlIntents.g.swift")
            .ShouldContain($"{Intent}        await openWatchiousControl(\"/week/\\\"1\\\"\")\n        return .result()\n    }}\n}}".ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Toggle_HasASymbolForEachState_AndAnIntentWithTheNewOne()
    {
        // Act
        var problems = Write(
            "control=silent\t\tSilent\t\tBell\t\t\tbell.slash.fill\t\t\tTrue",
            "control=light\t\tLight\t\tSun\t\tMoon\t\t\t\ttrue",
            "control=sound\t\tSound\t\t\tear\t\t\t\t\ttrue");

        // Assert
        problems.ShouldBeEmpty();
        var extension = Read("Glance/Controls.swift");
        extension.ShouldContain("""
                    makeControlToggle(
                        kind: "controls.silent",
                        title: LocalizedStringResource("controls.silent.title", defaultValue: "Silent"),
                        description: LocalizedStringResource("controls.silent.description", defaultValue: "Silent"),
                        symbol: "bell.fill",
                        offSymbol: "bell.slash.fill",
                        action: ControlIntent_silent())
            """.ReplaceLineEndings("\n"));
        extension.ShouldContain("symbol: \"sun.max.fill\",\n            offSymbol: \"moon.fill\"");
        extension.ShouldContain("symbol: \"ear\",\n            offSymbol: \"ear\"");
        extension.ShouldNotContain("setWatchiousControl");
        Read("controls/ControlIntents.g.swift").ShouldContain("""
            struct ControlIntent_silent: SetValueIntent {
                static let persistentIdentifier = "ControlIntent_silent"
                static let title = LocalizedStringResource("controls.silent.title", defaultValue: "Silent")
                static let isDiscoverable = false
                static let supportedModes: IntentModes = .background
                static let allowedExecutionTargets: IntentExecutionTargets = .main

                @Parameter(title: LocalizedStringResource("controls.silent.title", defaultValue: "Silent"))
                var value: Bool

                func perform() async throws -> some IntentResult {
                    await setWatchiousControl("silent", isOn: value)
                    return .result()
                }
            }
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void AppIntent_IsNamedInTheExtensionOnce_AndOnlyTheAppsOwnFileDoesIt()
    {
        // Act
        var problems = Write(
            $"{AddTap}\tplus.app",
            "control=tap\t\t\t\t\t\t\t\t\tadd_tap",
            "control=tap_too\t\tOne more\tOnce more.\tHeart\t\t\t\t\tadd_tap",
            "control=tap_again\t\tAgain\t\tHeart\tear\t\t\t\tadd_tap");

        // Assert
        problems.ShouldBeEmpty();
        var extension = Read("Glance/Controls.swift");
        extension.ShouldContain("defaultValue: \"Adds a tap.\"),\n            symbol: \"plus.app\",\n            action: AppIntent_add_tap())");
        extension.ShouldContain("defaultValue: \"Once more.\"),\n            symbol: \"heart.fill\",\n            action: AppIntent_add_tap())");
        extension.ShouldContain("            symbol: \"ear\",\n            action: AppIntent_add_tap())");
        extension.Split("struct AppIntent_add_tap: AppIntent {").Length.ShouldBe(2);
        extension.ShouldContain("static let persistentIdentifier = \"add_tap\"");
        extension.ShouldContain("    func perform() async throws -> some IntentResult & ProvidesDialog {\n        .result(dialog: \"\")\n    }");
        extension.ShouldNotContain("performWatchiousAppIntent");
        Read("controls/ControlIntents.g.swift").ShouldNotContain("struct");
    }

    [Fact]
    public void Texts_AreThereInEachLanguage_AlsoThoseOfAnAppIntent()
    {
        // Act
        Write(
            "app-intent=other\t\tOther", "app-intent=other\tde\tAnders",
            AddTap, "app-intent=add_tap\tsk\tPridať ťuknutie\tPridá ťuknutie.",
            "control=tap\t\t\t\t\t\t\t\t\tadd_tap",
            "control=tap_too\t\tOne more\t\t\t\t\t\t\tadd_tap",
            "control=week\t\tWeek\tShows it.\tCalendar\t\t\t\t/week", "control=week\tar\tأسبوع\tيعرضه.");

        // Assert
        Directory.GetDirectories(Path.Combine(_folder, "Glance"), "*.lproj").Select(Path.GetFileName).ShouldBe(["ar.lproj", "en.lproj", "sk.lproj"], ignoreOrder: true);
        ReadTexts("en").ShouldBe(
        [
            "controls.tap.title=Add a tap", "controls.tap.description=Adds a tap.",
            "controls.tap_too.title=One more", "controls.tap_too.description=Adds a tap.",
            "controls.week.title=Week", "controls.week.description=Shows it.",
        ]);
        ReadTexts("sk").ShouldBe(
        [
            "controls.tap.title=Pridať ťuknutie", "controls.tap.description=Pridá ťuknutie.",
            "controls.tap_too.title=One more", "controls.tap_too.description=Pridá ťuknutie.",
            "controls.week.title=Week", "controls.week.description=Shows it.",
        ]);
        ReadTexts("ar").TakeLast(2).ShouldBe(["controls.week.title=أسبوع", "controls.week.description=يعرضه."]);
    }

    [Fact]
    public void Bundle_HasThemBehindTheWidgets_InGroupsThatSwiftUITakes()
    {
        // Act
        Write(["card=today\t\t\tToday", .. Enumerable.Range(1, 9).Select(number => $"control=c{number}\t\tNumber {number}\t\tRun\t\t\t\t/{number}")]);

        // Assert
        var bundle = Read("Glance/GlanceBundle.swift");
        bundle.ShouldContain("        Card_today()\n        Control_c1()\n");
        bundle.ShouldContain("        Control_c8()\n        GlanceBundle2().body\n    }");
        bundle.ShouldContain("        Control_c9()\n    }");
    }

    [Fact]
    public void WearOS_GetsNothingOfThem()
    {
        // Act
        var problems = WriteFor("Wear OS", "card=today\t\t\tToday", "control=week\t\tWeek\t\tCalendar\t\t\t\t/week");

        // Assert
        problems.ShouldBeEmpty();
        Directory.GetFiles(Path.Combine(_folder, "Glance"), "*", SearchOption.AllDirectories).ShouldAllBe(file => !File.ReadAllText(file).Contains("eek"));
    }

    [Theory]
    [InlineData("Week\t\tWeek\t\tRun\t\t\t\t/week", "The id of a WatchiousControlWidget has only small letters, digits and _, and starts with a letter, not Week.")]
    [InlineData("week\t\tWeek\t\tRun", "The WatchiousControlWidget week needs one of these: a Route for the page that it opens, an AppIntent that it runs, or IsToggle=\"true\".")]
    [InlineData("week\t\tWeek\t\tRun\t\t\t\t\t\tfalse", "The WatchiousControlWidget week needs one of these: ")]
    [InlineData("week\t\tWeek\t\tRun\t\t\t\t/week\t\ttrue", "The WatchiousControlWidget week needs one of these: ")]
    [InlineData("week\t\tWeek\t\tRun\t\t\t\t/week\tadd_tap", "The WatchiousControlWidget week needs one of these: ")]
    [InlineData("week\t\tWeek\t\tRun\t\t\t\t\t\tyes", "The WatchiousControlWidget week has the IsToggle yes. It must be true or false.")]
    [InlineData("week\t\tWeek\t\tRun\t\t\t\tweek", "The WatchiousControlWidget week has the Route week. A route starts with /, such as /week.")]
    [InlineData("week\t\tWeek\t\tRun\t\t\t\t\tgone", "The WatchiousControlWidget week runs the app intent gone, which the project doesn't have. Add <WatchiousAppIntent Include=\"gone\" ")]
    [InlineData("week\t\t\t\tRun\t\t\t\t/week", "The WatchiousControlWidget week needs a Title, under which the watch lists it.")]
    [InlineData("week\t\tWeek\t\tRunning\t\t\t\t/week", "The WatchiousControlWidget week has the unknown Icon Running. Take one of Watchious.Controls.Icon, or an SF Symbol as AppleSymbol.")]
    [InlineData("week\t\tWeek\t\tRun\t\tRunning\t\t\t\ttrue", "The WatchiousControlWidget week has the unknown OffIcon Running. Take one of Watchious.Controls.Icon, or an SF Symbol as OffAppleSymbol.")]
    [InlineData("week\t\tWeek\t\t\t\t\t\t/week", "The WatchiousControlWidget week needs an Icon or an AppleSymbol, which is often all that the watch shows of it.")]
    [InlineData("week\t\t\t\t\t\t\t\t\tplain", "The WatchiousControlWidget week needs an Icon or an AppleSymbol, ")]
    [InlineData("week\t\tWeek\t\tRun\t\t\t\t/week|week\t\tWeek\t\tRun\t\t\t\t/week", "Two WatchiousControlWidget items without a Language have the id week. Only one can have it.")]
    [InlineData("week\t\tWeek\t\tRun\t\t\t\t/week|week\tsk\tTýždeň|week\tsk\tTýždeň", "Two WatchiousControlWidget items with the Language sk have the id week. Only one can have it.")]
    [InlineData("week\tsk\tTýždeň", "The WatchiousControlWidget week has only texts for a Language. Add one with its Title, without a Language.")]
    public void Mistake_IsAnErrorOfTheProject(string items, string expected)
    {
        // Act
        var problems = Write([AddTap, "app-intent=plain\t\tPlain", .. items.Split('|').Select(item => $"control={item}")]);

        // Assert
        problems.Distinct().ShouldHaveSingleItem().ShouldStartWith($"App.csproj : error WATCHIOUS046: Watchious: {expected}");
        problems[0].ShouldEndWith(" (https://example.com/WATCHIOUS046)");
        Directory.Exists(Path.Combine(_folder, "Glance")).ShouldBeFalse();
        Directory.Exists(Path.Combine(_folder, "controls")).ShouldBeFalse();
    }

    private IReadOnlyList<string> Write(params string[] items)
    {
        return WriteFor("watchOS", items);
    }

    private IReadOnlyList<string> WriteFor(string platform, params string[] items)
    {
        var settings = Path.Combine(_folder, "glance.settings");
        File.WriteAllLines(settings,
        [
            $"platform={platform}",
            $"output={Path.Combine(_folder, "Glance")}",
            "neutral-language=en",
            "app-group=group.com.example.app",
            "project=App.csproj",
            "help-link=https://example.com/WATCHIOUS",
            $"host-output={Path.Combine(_folder, "controls")}",
            $"symbols={Symbols}",
            .. items,
        ]);
        using var output = new StringWriter();
        var exitCode = GlanceCommand.Run(GlanceSettings.Read(settings), output);
        var problems = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        exitCode.ShouldBe(problems.Length > 0 ? 1 : 0);
        return problems;
    }

    private string Read(string name)
    {
        return File.ReadAllText(Path.Combine(_folder, name));
    }

    private IEnumerable<string> ReadTexts(string language)
    {
        var texts = XDocument.Parse(Read($"Glance/{language}.lproj/Localizable.strings")).Root!.Element("dict")!.Elements().Select(element => element.Value).Chunk(2);
        return texts.Select(text => $"{text[0]}={text[1]}");
    }
}
