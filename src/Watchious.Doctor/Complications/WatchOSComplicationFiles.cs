using System.Security;

namespace Watchious.Doctor.Complications;

/// <summary>The bundle of widgets, their texts and the extension's property lists. The widget itself is in the package: ComplicationWidget.swift.</summary>
internal static class WatchOSComplicationFiles
{
    // SwiftUI's builder of a bundle takes ten, one of which is the next bundle.
    private const int BundleSize = 9;

    public static IReadOnlyDictionary<string, string> Create(ComplicationSettings settings)
    {
        var files = new Dictionary<string, string>
        {
            ["Complications.swift"] = CreateBundle([.. settings.Declarations], settings.AppGroup!),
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
                string.Concat(settings.Declarations.Select(complication => CreateTexts(settings.Translate(complication, language)))));
        }

        return files;
    }

    private static string CreateBundle(IReadOnlyList<ComplicationItem> complications, string appGroup)
    {
        var groups = complications.Chunk(BundleSize).ToList();
        var bundles = groups.Select((group, index) => $$"""
            {{(index == 0 ? "@main\n" : "")}}struct Complications{{index + 1}}: WidgetBundle {
                var body: some Widget {
            {{string.Concat(group.Select(complication => $"        Complication_{complication.Id}()\n"))}}{{(index + 1 < groups.Count ? $"        Complications{index + 2}().body\n" : "")}}    }
            }

            """);
        var widgets = complications.Select(complication => $$"""
            struct Complication_{{complication.Id}}: Widget {
                var body: some WidgetConfiguration {
                    makeComplication("{{complication.Id}}", types: [{{string.Join(", ", complication.Types.Select(TypeOf))}}])
                }
            }

            """);
        return $"""
            import SwiftUI
            import WidgetKit

            let complicationAppGroup = "{appGroup}"

            {string.Join('\n', bundles.Concat(widgets))}
            """;
    }

    private static string TypeOf(string type)
    {
        return $".{char.ToLowerInvariant(type[0])}{type[1..]}";
    }

    private static string CreateTexts(ComplicationItem complication)
    {
        return $"""
                <key>{complication.Id}_title</key>
                <string>{SecurityElement.Escape(complication.Title)}</string>
                <key>{complication.Id}_description</key>
                <string>{SecurityElement.Escape(complication.Description ?? complication.Title)}</string>
                <key>{complication.Id}_preview</key>
                <string>{SecurityElement.Escape(complication.CreatePreview())}</string>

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
