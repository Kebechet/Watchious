using System.Security;

namespace Watchious.Doctor.Glance;

/// <summary>
/// The bundle of widgets, their texts and the extension's property lists. The widgets themselves are in the package: ComplicationWidget.swift,
/// GlanceCardWidget.swift and ControlWidgets.swift.
/// </summary>
internal static class WatchOSGlanceFiles
{
    // SwiftUI's builder of a bundle takes ten, one of which is the next bundle.
    private const int BundleSize = 9;

    public static IReadOnlyDictionary<string, string> Create(GlanceSettings settings)
    {
        var files = new Dictionary<string, string>
        {
            ["GlanceBundle.swift"] = CreateBundle(settings),
            ["Entitlements.plist"] = PropertyList.Create($"""
                    <key>com.apple.security.application-groups</key>
                    <array>
                        <string>{SecurityElement.Escape(settings.AppGroup)}</string>
                    </array>

                """),
            ["Info.plist"] = PropertyList.Create($"""
                    <key>CFBundleDevelopmentRegion</key>
                    <string>{SecurityElement.Escape(settings.NeutralLanguage)}</string>
                {(settings.UsesLocation ? "    <key>NSWidgetWantsLocation</key>\n    <true/>\n" : "")}
                """),
        };
        var controls = settings.Controls;
        if (controls is not null)
        {
            files["Controls.swift"] = WatchOSControlFiles.CreateControls(controls);
        }

        foreach (var language in settings.Languages)
        {
            files[$"{language}.lproj/Localizable.strings"] = PropertyList.CreateTexts(
            [
                .. settings.Declarations.SelectMany(item => CreateTexts(settings.Translate(item, language))),
                .. controls?.Declarations.SelectMany(control => WatchOSControlFiles.CreateTexts(controls.Complete(control, language))) ?? [],
            ]);
        }

        return files;
    }

    private static string CreateBundle(GlanceSettings settings)
    {
        var items = settings.Declarations.ToList();
        var groups = items.Select(TypeNameOf).Concat(settings.Controls?.Declarations.Select(WatchOSControlFiles.TypeNameOf) ?? []).Chunk(BundleSize).ToList();
        var bundles = groups.Select((group, index) => $$"""
            {{(index == 0 ? "@main\n" : "")}}struct GlanceBundle{{index + 1}}: WidgetBundle {
                var body: some Widget {
            {{string.Concat(group.Select(name => $"        {name}()\n"))}}{{(index + 1 < groups.Count ? $"        GlanceBundle{index + 2}().body\n" : "")}}    }
            }

            """);
        var widgets = items.Select(item => $$"""
            struct {{TypeNameOf(item)}}: Widget {
                var body: some WidgetConfiguration {
                    {{(item.IsCard ? $"makeCard(\"{item.Id}\")" : $"makeComplication(\"{item.Id}\", types: [{string.Join(", ", item.Types.Select(TypeOf))}])")}}
                }
            }

            """);
        return $"""
            import SwiftUI
            import WidgetKit

            let glanceAppGroup = "{settings.AppGroup}"

            {string.Join('\n', bundles.Concat(widgets))}
            """;
    }

    private static string TypeNameOf(GlanceItem item)
    {
        return $"{(item.IsCard ? "Card" : "Complication")}_{item.Id}";
    }

    private static string TypeOf(string type)
    {
        return $".{char.ToLowerInvariant(type[0])}{type[1..]}";
    }

    // With the widget's kind in front (AppleGlanceSurface.cs), as a complication and a card may have the same id.
    private static IEnumerable<KeyValuePair<string, string>> CreateTexts(GlanceItem item)
    {
        var kind = $"{(item.IsCard ? "cards" : "complications")}.{item.Id}";
        yield return new($"{kind}.title", item.Title!);
        yield return new($"{kind}.description", item.Description ?? item.Title!);
        yield return new($"{kind}.preview", item.CreatePreview());
    }
}
