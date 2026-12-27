using System.Security;

namespace Watchious.Doctor.Glance;

/// <summary>
/// The bundle of widgets, their texts and the extension's property lists. The widgets themselves are in the package: ComplicationWidget.swift
/// and GlanceCardWidget.swift.
/// </summary>
internal static class WatchOSGlanceFiles
{
    // SwiftUI's builder of a bundle takes ten, one of which is the next bundle.
    private const int BundleSize = 9;

    public static IReadOnlyDictionary<string, string> Create(GlanceSettings settings)
    {
        var files = new Dictionary<string, string>
        {
            ["GlanceBundle.swift"] = CreateBundle([.. settings.Declarations], settings.AppGroup!),
            ["Entitlements.plist"] = CreatePropertyList($"""
                    <key>com.apple.security.application-groups</key>
                    <array>
                        <string>{SecurityElement.Escape(settings.AppGroup)}</string>
                    </array>

                """),
            ["Info.plist"] = CreatePropertyList($"""
                    <key>CFBundleDevelopmentRegion</key>
                    <string>{SecurityElement.Escape(settings.NeutralLanguage)}</string>

                """),
        };
        foreach (var language in settings.Languages)
        {
            files[$"{language}.lproj/Localizable.strings"] = CreatePropertyList(
                string.Concat(settings.Declarations.Select(item => CreateTexts(settings.Translate(item, language)))));
        }

        return files;
    }

    private static string CreateBundle(IReadOnlyList<GlanceItem> items, string appGroup)
    {
        var groups = items.Chunk(BundleSize).ToList();
        var bundles = groups.Select((group, index) => $$"""
            {{(index == 0 ? "@main\n" : "")}}struct GlanceBundle{{index + 1}}: WidgetBundle {
                var body: some Widget {
            {{string.Concat(group.Select(item => $"        {TypeNameOf(item)}()\n"))}}{{(index + 1 < groups.Count ? $"        GlanceBundle{index + 2}().body\n" : "")}}    }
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

            let glanceAppGroup = "{appGroup}"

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
    private static string CreateTexts(GlanceItem item)
    {
        var kind = $"{(item.IsCard ? "cards" : "complications")}.{item.Id}";
        return $"""
                <key>{kind}.title</key>
                <string>{SecurityElement.Escape(item.Title)}</string>
                <key>{kind}.description</key>
                <string>{SecurityElement.Escape(item.Description ?? item.Title)}</string>
                <key>{kind}.preview</key>
                <string>{SecurityElement.Escape(item.CreatePreview())}</string>

            """;
    }

    private static string CreatePropertyList(string content)
    {
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
            {content}</dict>
            </plist>

            """;
    }
}
