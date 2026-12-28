using System.Text.RegularExpressions;
using Shouldly;
using Watchious.Controls;
using Watchious.Controls.Graphics;
using Xunit;

namespace Watchious.Core.Tests;

// The names the C# controls send are plain strings that each host matches by hand, so a control, attribute, event or
// value added to C# but not to a host would only show up as a missing or wrongly styled element
// (https://github.com/Kebechet/Watchious/issues/3). Here each name only has to appear somewhere in a host's sources. Which
// control reads it is checked while each host draws the golden files (GoldenFile), which have every attribute of every control:
// here for the preview, and in the hosts' own tests for Compose and SwiftUI.
public partial class HostCoverageTests
{
    // Read by the C# side only: tests find navigation pages by their route.
    private static readonly string[] CSharpOnlyAttributes = ["Route"];

    // Read by one watch host only, and by the preview, which draws both platforms.
    private static readonly Dictionary<string, string> PlatformOnlyAttributes = new()
    {
        [nameof(Image.AppleSymbol)] = "watchOS",
        [nameof(Image.MaterialIcon)] = "WearOS",
        [nameof(ITheme.UseDynamicColor)] = "WearOS",
        [nameof(TextField.UseSystemInput)] = "WearOS",
        ["DismissText"] = "watchOS",
        ["BackText"] = "watchOS",
        ["CancelledBackCount"] = "watchOS",
        ["IsModal"] = "watchOS",
        // Of a notification that the app draws itself. watchOS knows which of them take taps before there is one.
        ["Id"] = "watchOS",
        ["IsInteractive"] = "Preview",
    };

    // The preview shows the exception itself where a watch says that something went wrong. And it shows only what C# has changed, so a
    // cancelled way back leaves nothing to undo. Every text is written with the computer's keyboard.
    private static readonly string[] NotInPreview = ["ErrorText", "DismissText", "CancelledBackCount", nameof(TextField.UseSystemInput), nameof(DigitalCrownRotation.IsHapticFeedbackEnabled)];

    private static readonly string Root = FindRepositoryRoot();

    private static readonly Dictionary<string, string[]> HostSources = new()
    {
        ["watchOS"] = Directory.GetFiles(Path.Combine(Root, "platforms", "watchOS", "Host"), "*.swift"),
        ["WearOS"] = Directory.GetFiles(Path.Combine(Root, "platforms", "WearOS", "host", "src", "main", "kotlin"), "*.kt", SearchOption.AllDirectories),
        ["Preview"] = Directory.GetFiles(Path.Combine(Root, "src", "Watchious.Preview", "wwwroot"), "*.js"),
    };

    public static TheoryData<string> Hosts => [.. HostSources.Keys];

    // The preview maps text styles to CSS classes and draws every progress view alike, so it has no table of values.
    public static TheoryData<string> WatchHosts => ["watchOS", "WearOS"];

    [Theory]
    [MemberData(nameof(Hosts))]
    public void EveryControl_HasAViewInTheHost(string host)
    {
        // Arrange
        var source = HostSource(host);
        var controls = ControlsSource(OpenElement(), host);

        // Act
        var missing = controls.Where(control => !IsMatchedAsType(source, control)).ToList();

        // Assert
        controls.ShouldContain(nameof(Button));
        controls.ShouldContain("Page");
        missing.ShouldBeEmpty($"{host} has no view for these controls");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public void EveryAttribute_IsReadByTheHost(string host)
    {
        // Arrange
        var source = HostSource(host);
        var attributes = ControlsSource(AddAttribute(), host)
            .Except(CSharpOnlyAttributes)
            .Where(attribute => !PlatformOnlyAttributes.TryGetValue(attribute, out var platform) || platform == host || host == "Preview")
            .Where(attribute => host != "Preview" || !NotInPreview.Contains(attribute))
            .Select(attribute => attribute.StartsWith("on", StringComparison.Ordinal) ? attribute[2..] : attribute)
            .ToList();

        // Act
        var missing = attributes.Where(attribute => !source.Contains($"\"{attribute}\"", StringComparison.Ordinal)).ToList();

        // Assert
        attributes.ShouldContain(nameof(Label.Style));
        attributes.ShouldContain("click");
        missing.ShouldBeEmpty($"{host} doesn't read these attributes or events");
    }

    [Fact]
    public void EveryAttributeAndEventOfEveryControl_IsInTheGoldenFiles()
    {
        // Arrange
        var sent = ControlSources().SelectMany(file => NamesByControl(File.ReadAllText(file))).Distinct().ToList();

        // Act
        var recorded = GoldenFile.Names
            .SelectMany(name => GoldenFile.Parse(GoldenFile.Read(name)))
            .SelectMany(batch => batch.Tree)
            .SelectMany(line => NamesInTree(line))
            .Distinct();

        // Assert
        sent.ShouldContain("Label.Style");
        sent.ShouldContain("Label.Margin");
        sent.ShouldContain("Button.TextColor");
        sent.ShouldContain("NavigationStack.@back");
        sent.Except(recorded).ShouldBeEmpty("GoldenTests has no page that sends these");
    }

    [Fact]
    public void EveryAttributeOfEveryControl_IsReadByThePreview()
    {
        // Arrange
        var sent = ControlSources().SelectMany(file => NamesByControl(File.ReadAllText(file)))
            .Where(name => !name.Contains('@') && !CSharpOnlyAttributes.Contains(name.Split('.')[^1]) && !NotInPreview.Contains(name.Split('.')[^1]))
            .Distinct();

        // Act
        var read = new HashSet<string>();
        foreach (var platform in new[] { "wearos", "watchos" })
        {
            foreach (var name in GoldenFile.Names)
            {
                using var page = new PreviewPage(platform);
                foreach (var batch in GoldenFile.Parse(GoldenFile.Read(name)))
                {
                    page.Apply(batch.Patches);
                    page.TurnCrowns();
                }

                read.UnionWith(page.ReadAttributes);
            }
        }

        // Assert
        sent.Except(read).ShouldBeEmpty("the preview doesn't read these attributes of these controls");
    }

    [Theory]
    [MemberData(nameof(WatchHosts))]
    public void EveryEnumValue_IsKnownToTheHost(string host)
    {
        // Arrange
        var source = HostSource(host);
        var values = typeof(Label).Assembly.GetExportedTypes()
            .Where(type => type.IsEnum)
            .SelectMany(type => Enum.GetNames(type).Where(name => !IsNoFlag(type, name) && !IsNotSent(type, name)).Select(name => $"{type.Name}.{name}"))
            .ToList();

        // Act
        var missing = values.Where(value => !source.Contains($"\"{value.Split('.')[1]}\"", StringComparison.Ordinal)).ToList();

        // Assert
        values.ShouldContain($"{nameof(TextStyle)}.{nameof(TextStyle.Body)}");
        missing.ShouldBeEmpty($"{host} doesn't know these values");
    }

    // MatchParent is an attribute that isn't there, and a WindingMode is in a form's own words (PathGeometry.ToProtocol).
    private static bool IsNotSent(Type type, string name)
    {
        return (type == typeof(FlowDirection) && name == nameof(FlowDirection.MatchParent)) || type == typeof(WindingMode);
    }

    // Each host's own table of the shared icons. EveryEnumValue_IsKnownToTheHost can't see a missing one when its name
    // is also a control's, such as List.
    [Fact]
    public void EveryIcon_IsInEachHostsIconTable()
    {
        // Arrange
        var swift = File.ReadAllText(Path.Combine(Root, "platforms", "watchOS", "Host", "Symbols.swift"));
        var kotlin = File.ReadAllText(Path.Combine(Root, "platforms", "WearOS", "host", "src", "main", "kotlin", "com", "kebechet", "watchious", "host", "Icons.kt"));
        var preview = File.ReadAllText(Path.Combine(Root, "src", "Watchious.Preview", "wwwroot", "icons.js"));
        var icons = Enum.GetNames<Icon>();

        // Act
        var missingOnWatchOS = icons.Where(icon => !swift.Contains($"\"{icon}\": \"", StringComparison.Ordinal)).ToList();
        var missingOnWearOS = icons.Where(icon => !kotlin.Contains($"\"{icon}\" -> Icons.", StringComparison.Ordinal)).ToList();
        var missingInPreview = icons.Where(icon => !Regex.IsMatch(preview, $@"\b{icon}: """)).ToList();

        // Assert
        icons.ShouldContain(nameof(Icon.List));
        missingOnWatchOS.ShouldBeEmpty("watchOS has no SF Symbol for these icons");
        missingOnWearOS.ShouldBeEmpty("Wear OS has no Material icon for these icons");
        missingInPreview.ShouldBeEmpty("the preview has no Material Symbol for these icons");
    }

    // In a right-to-left layout. For watchOS only Apple knows them.
    [Fact]
    public void IconsThatTurnAroundOnWearOS_DoSoInThePreviewToo()
    {
        // Arrange
        var kotlin = File.ReadAllText(Path.Combine(Root, "platforms", "WearOS", "host", "src", "main", "kotlin", "com", "kebechet", "watchious", "host", "Icons.kt"));
        var preview = File.ReadAllText(Path.Combine(Root, "src", "Watchious.Preview", "wwwroot", "icons.js"));

        // Act
        var onTheWatch = Regex.Matches(kotlin, @"""(\w+)"" -> Icons\.AutoMirrored").Select(match => match.Groups[1].Value);
        var inThePreview = Regex.Matches(Regex.Match(preview, @"turningIcons = \{\s*wearos: \[([^\]]*)\]").Groups[1].Value, @"\w+").Select(match => match.Value);

        // Assert
        inThePreview.ShouldBe(onTheWatch, ignoreOrder: true);
        inThePreview.ShouldContain(nameof(Icon.ChevronBackward));
    }

    private static string HostSource(string host)
    {
        return string.Join('\n', HostSources[host].Select(File.ReadAllText));
    }

    // Each control's element name and attribute names, as RenderTreeBuilder calls in Watchious.Controls write them,
    // that the host must know. The controls in Controls/Wear and Controls/Apple are for one platform: its host and the preview must know their names,
    // while the other host shows nothing for them.
    private static List<string> ControlsSource(Regex call, string host)
    {
        var otherWatch = host switch { "watchOS" => "Wear", "WearOS" => "Apple", _ => null };
        return ControlSources()
            .SelectMany(file => call.Matches(File.ReadAllText(file)).Select(match => (Name: match.Groups["name"].Value, Folder: Path.GetFileName(Path.GetDirectoryName(file))!)))
            .GroupBy(found => found.Name)
            .Where(group => group.Any(found => found.Folder != otherWatch))
            .Select(group => group.Key)
            .ToList();
    }

    private static IEnumerable<string> ControlSources()
    {
        return Directory.GetFiles(Path.Combine(Root, "src", "Watchious.Controls"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    // "Button.Text" for an attribute and "Button.@click" for an event: the names that follow each OpenElement in the source.
    private static List<string> NamesByControl(string source)
    {
        var names = new List<string>();
        while (SharedAttributesCall().IsMatch(source))
        {
            source = SharedAttributesCall().Replace(source, call => SharedAttributes(call.Groups["method"].Value));
        }

        var elements = OpenElement().Matches(source);
        foreach (Match attribute in AddAttribute().Matches(source).Where(_ => elements.Count > 0))
        {
            var control = elements.Last(element => element.Index < attribute.Index).Groups["name"].Value;
            var name = attribute.Groups["name"].Value;
            names.Add(name.StartsWith("on", StringComparison.Ordinal) ? $"{control}.@{name[2..]}" : $"{control}.{name}");
        }

        return names;
    }

    // The attributes that a method of View, TextControl, TextInput, ScrollableView or FocusableView adds to each control that calls it.
    private static string SharedAttributes(string method)
    {
        var folder = Path.Combine(Root, "src", "Watchious.Controls", "Controls");
        var source = string.Concat(new[] { "View.cs", "TextControl.cs", "TextInput.cs", "ScrollableView.cs", "FocusableView.cs" }.Select(file => File.ReadAllText(Path.Combine(folder, file))));
        var start = source.IndexOf($"void {method}(", StringComparison.Ordinal);
        return source[start..source.IndexOf("    }", start, StringComparison.Ordinal)];
    }

    // The same names of a line of a golden file's tree, such as: 5 Button IsEnabled="true" Text="Start" @click=2
    private static IEnumerable<string> NamesInTree(string line)
    {
        var control = line.TrimStart().Split(' ')[1];
        return NameInTree().Matches(line).Select(match => $"{control}.{match.Groups["name"].Value}");
    }

    // The None of a [Flags] enum is never sent.
    private static bool IsNoFlag(Type enumType, string name)
    {
        return enumType.IsDefined(typeof(FlagsAttribute), false) && Convert.ToInt32(Enum.Parse(enumType, name)) == 0;
    }

    // A case of a switch on the node type in Swift and JavaScript, a branch of a Kotlin when, or a comparison.
    private static bool IsMatchedAsType(string source, string control)
    {
        var name = Regex.Escape($"\"{control}\"");
        return Regex.IsMatch(source, $@"case\s+(""[\w.]+""\s*,\s*)*{name}|{name}(\s*,\s*""[\w.]+"")*\s*->|==+\s*{name}");
    }

    internal static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "platforms")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("The repository root wasn't found above the test output.");
    }

    [GeneratedRegex(@" (?<name>@?\w+)=(""([^""\\]|\\.)*""|\d+)")]
    private static partial Regex NameInTree();

    [GeneratedRegex(@"OpenElement\(\d+,\s*(nameof\((?<name>\w+)\)|""(?<name>[\w.]+)"")\)")]
    private static partial Regex OpenElement();

    [GeneratedRegex(@"\b(?<method>AddViewAttributes|AddTextAttributes|AddInputAttributes|AddTextColor|AddScrollAttributes|AddFocusAttributes)\(builder(, \w+)?\);")]
    private static partial Regex SharedAttributesCall();

    [GeneratedRegex(@"AddAttribute\([\w +]+,\s*(nameof\((?<name>\w+)\)|""(?<name>\w+)"")")]
    private static partial Regex AddAttribute();
}
