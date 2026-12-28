using System.Xml.Linq;
using Shouldly;
using Watchious.Doctor.AppIntents;
using Xunit;

namespace Watchious.Core.Tests;

// What the build writes for an Apple Watch from the project's WatchiousAppIntent items: src/Watchious.AppIntents/build and
// src/Watchious.Doctor/AppIntents.
public sealed class AppIntentFilesTests : IDisposable
{
    private static readonly string Symbols = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "platforms", "watchOS", "Host", "Symbols.swift");

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-intents-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Swift_HasATypeForEachIntent_AndAShortcutForEachWithPhrases()
    {
        // Act
        var problems = Write(
            "start_run\t\t Start run \tStarts a \"run\".\tStart a run with {app}; Run with {app};\tRun\t\ttrue",
            "add_water\t\tAdd water\t\tAdd water in {app}\tRun\tdrop.fill",
            "quiet\t\tWithout a phrase");

        // Assert
        problems.ShouldBeEmpty();
        var swift = Read("AppIntents.g.swift");
        swift.ShouldContain("""
            struct AppIntent_start_run: AppIntent {
                static let persistentIdentifier = "start_run"
                static let title = LocalizedStringResource("start_run.title", defaultValue: "Start run", table: "WatchiousAppIntents")
                static let description: IntentDescription? = IntentDescription(LocalizedStringResource("start_run.description", defaultValue: "Starts a \"run\".", table: "WatchiousAppIntents"))
                static let supportedModes: IntentModes = .foreground(.immediate)
                static let allowedExecutionTargets: IntentExecutionTargets = .main

                func perform() async throws -> some IntentResult & ProvidesDialog {
                    try await performWatchiousAppIntent("start_run")
                }
            }
            """.ReplaceLineEndings("\n"));
        swift.ShouldContain("struct AppIntent_quiet: AppIntent {");
        swift.Split("IntentModes = .background").Length.ShouldBe(3);
        swift.Split("IntentDescription? = nil").Length.ShouldBe(3);
        swift.ShouldContain("""
                    AppShortcut(
                        intent: AppIntent_start_run(),
                        phrases: ["Start a run with \(.applicationName)", "Run with \(.applicationName)"],
                        shortTitle: LocalizedStringResource("start_run.title", defaultValue: "Start run", table: "WatchiousAppIntents"),
                        systemImageName: "figure.run")
            """.ReplaceLineEndings("\n"));
        swift.ShouldContain("systemImageName: \"drop.fill\")");
        swift.ShouldNotContain("intent: AppIntent_quiet()");
    }

    [Fact]
    public void WorkoutsForTheActionButton_AreOneIntentMore_WhichRunsThem()
    {
        // Act
        var problems = Write(
            "start_run\t\tStart run\tRecords a \"run\".\tStart a run with {app}\tRun\t\ttrue\tStartWorkout",
            "repeat\t\tRepeat it\t\t\t\t\tTrue\tStartWorkout",
            "mark_lap\t\tMark lap",
            "hold\t\tHold\t\t\t\t\t\tPauseWorkout",
            "go_on\t\tGo on\t\t\t\t\t\tResumeWorkout");

        // Assert
        problems.ShouldBeEmpty();
        var swift = Read("AppIntents.g.swift");
        swift.ShouldContain("struct AppIntent_start_run: AppIntent {");
        swift.ShouldContain("struct AppIntent_mark_lap: AppIntent {");
        swift.ShouldContain("struct AppIntent_hold: PauseWorkoutIntent {");
        swift.ShouldContain("struct AppIntent_go_on: ResumeWorkoutIntent {");
        swift.ShouldContain("""
            enum WatchiousWorkoutStyle: String, AppEnum {
                case workout_start_run = "start_run"
                case workout_repeat = "repeat"

                static let typeDisplayRepresentation = TypeDisplayRepresentation(name: LocalizedStringResource("start_run.title", defaultValue: "Start run", table: "WatchiousAppIntents"))
                static let caseDisplayRepresentations: [WatchiousWorkoutStyle: DisplayRepresentation] = [
                    .workout_start_run: DisplayRepresentation(title: LocalizedStringResource("start_run.title", defaultValue: "Start run", table: "WatchiousAppIntents"), subtitle: LocalizedStringResource("start_run.description", defaultValue: "Records a \"run\".", table: "WatchiousAppIntents")),
                    .workout_repeat: DisplayRepresentation(title: LocalizedStringResource("repeat.title", defaultValue: "Repeat it", table: "WatchiousAppIntents")),
                ]
            }

            struct WatchiousStartWorkout: StartWorkoutIntent {
                static let title = LocalizedStringResource("start_run.title", defaultValue: "Start run", table: "WatchiousAppIntents")
                static let supportedModes: IntentModes = .foreground(.immediate)
                static let allowedExecutionTargets: IntentExecutionTargets = .main
                static var suggestedWorkouts: [WatchiousStartWorkout] {
                    [WatchiousStartWorkout(style: .workout_start_run), WatchiousStartWorkout(style: .workout_repeat)]
                }
            """.ReplaceLineEndings("\n"));
        swift.ShouldContain("    init() {\n        workoutStyle = .workout_start_run\n    }\n");
        swift.ShouldContain("        _ = try await performWatchiousAppIntent(workoutStyle.rawValue)\n        return .result()\n");
        swift.ShouldContain("""
                    switch id {
                    case "start_run": try await WatchiousStartWorkout().donate(result: .result(actionButtonIntent: AppIntent_start_run()))
                    case "repeat": try await WatchiousStartWorkout().donate(result: .result(actionButtonIntent: AppIntent_repeat()))
                    case "mark_lap": try await WatchiousStartWorkout().donate(result: .result(actionButtonIntent: AppIntent_mark_lap()))
                    case "hold": try await WatchiousStartWorkout().donate(result: .result(actionButtonIntent: AppIntent_hold()))
                    case "go_on": try await WatchiousStartWorkout().donate(result: .result(actionButtonIntent: AppIntent_go_on()))
                    default: break
                    }
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void ProjectWithoutAWorkoutForTheActionButton_HasNothingOfIt()
    {
        // Act
        Write("start_run\t\tStart run\t\t\t\t\ttrue", "hold\t\tHold\t\t\t\t\t\tPauseWorkout", "go_on\t\tGo on\t\t\t\t\t\tResumeWorkout");

        // Assert
        var swift = Read("AppIntents.g.swift");
        swift.ShouldNotContain("StartWorkout");
        swift.ShouldNotContain("WatchiousActionButton");
        swift.ShouldContain("struct AppIntent_hold: PauseWorkoutIntent {");
    }

    [Fact]
    public void Swift_WithoutAnyPhrases_HasNoShortcuts_SoThatTheAppCanHaveItsOwn()
    {
        // Act
        Write("quiet\t\tWithout a phrase");

        // Assert
        Read("AppIntents.g.swift").ShouldNotContain("AppShortcutsProvider");
        Directory.GetFiles(_folder, "AppShortcuts.strings", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    [Fact]
    public void Texts_AreThereInEachLanguage_AndWithoutATranslationInTheNeutralOne()
    {
        // Act
        Write(
            "start_run\t\tStart run\tStarts & opens it.\tStart a run with {app};Run with {app}\tRun",
            "start_run\tsk\tZačať beh\t\tZačni beh v aplikácii {app}",
            "quiet\t\tWithout a phrase");

        // Assert
        ReadTexts("en.lproj/WatchiousAppIntents.strings").ShouldBe(
            ["start_run.title=Start run", "start_run.description=Starts & opens it.", "quiet.title=Without a phrase"]);
        ReadTexts("sk.lproj/WatchiousAppIntents.strings").ShouldBe(
            ["start_run.title=Začať beh", "start_run.description=Starts & opens it.", "quiet.title=Without a phrase"]);
        ReadTexts("en.lproj/AppShortcuts.strings").ShouldBe(
            ["Start a run with ${applicationName}=Start a run with ${applicationName}", "Run with ${applicationName}=Run with ${applicationName}"]);
        ReadTexts("sk.lproj/AppShortcuts.strings").ShouldBe(
            ["Start a run with ${applicationName}=Začni beh v aplikácii ${applicationName}", "Run with ${applicationName}=Run with ${applicationName}"]);
    }

    [Fact]
    public void AnotherBuild_KeepsWhatIsTheSame_AndDeletesWhatIsGone()
    {
        // Arrange
        Write("start_run\t\tStart run\t\tRun with {app}\tRun", "start_run\tsk\tZačať beh");
        var swift = Path.Combine(_folder, "files", "AppIntents.g.swift");
        var before = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(swift, before);

        // Act
        Write("start_run\t\tStart run\t\tRun with {app}\tRun");

        // Assert
        File.GetLastWriteTimeUtc(swift).ShouldBe(before);
        Directory.GetFiles(Path.Combine(_folder, "files"), "*.strings", SearchOption.AllDirectories)
            .Select(file => Path.GetFileName(Path.GetDirectoryName(file))).Distinct().ShouldBe(["en.lproj"]);
    }

    [Theory]
    [InlineData("StartRun\t\tStart run", "The id of a WatchiousAppIntent has only small letters, digits and _, and starts with a letter, not StartRun.")]
    [InlineData("run\t\t", "The WatchiousAppIntent run needs a Title, under which the Shortcuts app lists it.")]
    [InlineData("run\t\tRun\t\t\t\t\tyes", "The OpensApp of the WatchiousAppIntent run must be true or false, not yes.")]
    [InlineData("run\t\tRun\t\t\tRunning", "The WatchiousAppIntent run has the unknown Icon Running.")]
    [InlineData("run\t\tRun\t\tRun with {app}", "The WatchiousAppIntent run has Phrases, so it needs an Icon or an AppleSymbol")]
    [InlineData("run\t\tRun\t\tStart running\tRun", "The phrase \"Start running\" of the WatchiousAppIntent run needs {app} once")]
    [InlineData("run\t\tRun\t\t{app} with {app}\tRun", "The phrase \"{app} with {app}\" of the WatchiousAppIntent run needs {app} once")]
    [InlineData("run\t\tRun|run\t\tAgain", "Two WatchiousAppIntent items without a Language have the id run.")]
    [InlineData("run\t\tRun|run\tsk\tBeh|run\tsk\tBeh", "Two WatchiousAppIntent items with the Language sk have the id run.")]
    [InlineData("run\tsk\tBeh", "The WatchiousAppIntent run has only texts for a Language.")]
    [InlineData("run\t\tRun\t\t\t\t\ttrue\tstart", "The WatchiousAppIntent run has the ActionButton start. It must be StartWorkout, PauseWorkout or ResumeWorkout.")]
    [InlineData("run\t\tRun\t\t\t\t\t\tStartWorkout", "The WatchiousAppIntent run starts a workout for the Action button, which opens the app, so it needs OpensApp=\"true\".")]
    [InlineData("run\t\tRun\t\t\t\t\tfalse\tStartWorkout", "The WatchiousAppIntent run starts a workout for the Action button, which opens the app, so it needs OpensApp=\"true\".")]
    [InlineData("hold\t\tHold\t\t\t\t\t\tPauseWorkout", "1 WatchiousAppIntent items have the ActionButton PauseWorkout and 0 ResumeWorkout.")]
    [InlineData("on\t\tOn\t\t\t\t\t\tResumeWorkout", "0 WatchiousAppIntent items have the ActionButton PauseWorkout and 1 ResumeWorkout.")]
    [InlineData("a\t\tA\t\t\t\t\t\tPauseWorkout|b\t\tB\t\t\t\t\t\tPauseWorkout|c\t\tC\t\t\t\t\t\tResumeWorkout", "2 WatchiousAppIntent items have the ActionButton PauseWorkout and 1 ResumeWorkout.")]
    [InlineData("run\t\tRun\t\tRun with {app}\tRun|run\tsk\tBeh\t\tBeh v {app};Bež v {app}", "The WatchiousAppIntent run has 2 Phrases for sk and 1 without a Language.")]
    public void Mistake_IsAnErrorOfTheProject(string items, string expected)
    {
        // Act
        var problems = Write(items.Split('|'));

        // Assert
        problems.ShouldHaveSingleItem().ShouldStartWith($"App.csproj : error WATCHIOUS045: Watchious: {expected}");
        Directory.Exists(Path.Combine(_folder, "files")).ShouldBeFalse();
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(11, 1)]
    public void Shortcuts_AreAtMostTen(int count, int errors)
    {
        // Act
        var problems = Write([.. Enumerable.Range(1, count).Select(number => $"run{number}\t\tRun {number}\t\tRun {number} with {{app}}\tRun")]);

        // Assert
        problems.Count.ShouldBe(errors);
    }

    // The same icons as the pages', from the host's own table.
    [Fact]
    public void Symbols_AreThereForEachIcon()
    {
        // Act
        var symbols = AppIntentsSettings.ReadSymbols(File.ReadAllText(Symbols));

        // Assert
        symbols.Keys.ShouldBe(Enum.GetNames<Watchious.Controls.Icon>(), ignoreOrder: true);
        symbols["Run"].ShouldBe("figure.run");
    }

    private IReadOnlyList<string> Write(params string[] items)
    {
        var settings = Path.Combine(_folder, "app-intents.settings");
        File.WriteAllLines(settings,
        [
            "project=App.csproj",
            "help-link=https://example.com/WATCHIOUS",
            $"output={Path.Combine(_folder, "files")}",
            "neutral-language=en",
            $"symbols={Symbols}",
            .. items.Select(item => $"app-intent={item}"),
        ]);
        using var output = new StringWriter();
        var exitCode = AppIntentsCommand.Run(AppIntentsSettings.Read(settings), output);
        var problems = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        exitCode.ShouldBe(problems.Length > 0 ? 1 : 0);
        return problems;
    }

    private string Read(string name)
    {
        return File.ReadAllText(Path.Combine(_folder, "files", name));
    }

    private IEnumerable<string> ReadTexts(string name)
    {
        var texts = XDocument.Parse(Read(name)).Root!.Element("dict")!.Elements().Select(element => element.Value).Chunk(2);
        return texts.Select(text => $"{text[0]}={text[1]}");
    }
}
