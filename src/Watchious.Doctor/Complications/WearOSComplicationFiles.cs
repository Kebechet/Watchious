using System.Security;

namespace Watchious.Doctor.Complications;

/// <summary>The services, their classes and their texts. The rest is in the library: WatchiousComplicationService.java.</summary>
internal static class WearOSComplicationFiles
{
    // The library's package, whose class they extend.
    private const string Package = "com.kebechet.watchious.glance";

    public static IReadOnlyDictionary<string, string> Create(ComplicationSettings settings)
    {
        var files = new Dictionary<string, string>
        {
            ["services.xml"] = CreateReceiver() + string.Concat(settings.Declarations.Select(complication => CreateService(complication, settings.AppIcon))),
        };
        foreach (var complication in settings.Declarations)
        {
            files[$"java/{Package.Replace('.', '/')}/Complication_{complication.Id}.java"] = CreateClass(complication);
        }

        foreach (var language in settings.Languages)
        {
            // values-b+pt+BR is Android's form for every language.
            var folder = language == settings.NeutralLanguage ? "values" : "values-b+" + language.Replace('-', '+');
            files[$"res/{folder}/watchious_complications.xml"] = CreateTexts(settings.Declarations.Select(complication => settings.Translate(complication, language)));
        }

        return files;
    }

    // In the services' process, where it asks for new data: WatchiousComplicationUpdates.java.
    private static string CreateReceiver()
    {
        return $"""
                <receiver android:name="{Package}.WatchiousComplicationUpdates" android:process=":glance" android:exported="false" />

            """;
    }

    // https://developer.android.com/training/wearables/complications/exposing-data
    private static string CreateService(ComplicationItem complication, string? appIcon)
    {
        var image = complication.Image ?? appIcon;
        var icon = image is null ? "" : $" android:icon=\"@drawable/{SecurityElement.Escape(image)}\"";
        return $"""
                <service android:name="{Package}.Complication_{complication.Id}" android:process=":glance" android:exported="true"
                         android:label="@string/watchious_complication_{complication.Id}_title"{icon}
                         android:permission="com.google.android.wearable.permission.BIND_COMPLICATION_PROVIDER">
                  <intent-filter>
                    <action android:name="android.support.wearable.complications.ACTION_COMPLICATION_UPDATE_REQUEST" />
                  </intent-filter>
                  <meta-data android:name="android.support.wearable.complications.SUPPORTED_TYPES" android:value="{string.Join(',', complication.Types.Select(TypeOf))}" />
                  <meta-data android:name="android.support.wearable.complications.UPDATE_PERIOD_SECONDS" android:value="0" />
                </service>

            """;
    }

    private static string TypeOf(string type)
    {
        return type switch
        {
            "ShortText" => "SHORT_TEXT",
            "LongText" => "LONG_TEXT",
            "RangedValue" => "RANGED_VALUE",
            "GoalProgress" => "GOAL_PROGRESS",
            "Icon" => "ICON",
            _ => throw new ArgumentException($"Unknown type of a complication: {type}.", nameof(type)),
        };
    }

    private static string CreateClass(ComplicationItem complication)
    {
        return $$"""
            package {{Package}};

            public final class Complication_{{complication.Id}} extends WatchiousComplicationService {
                public Complication_{{complication.Id}}() {
                    super("{{complication.Id}}");
                }
            }

            """;
    }

    private static string CreateTexts(IEnumerable<ComplicationItem> complications)
    {
        var texts = complications.Select(complication => $"""
              <string name="watchious_complication_{complication.Id}_title" formatted="false">{Escape(complication.Title!)}</string>
              <string name="watchious_complication_{complication.Id}_preview" formatted="false">{Escape(complication.CreatePreview())}</string>

            """);
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <resources>
            {string.Concat(texts)}</resources>

            """;
    }

    // https://developer.android.com/guide/topics/resources/string-resource#FormattingAndStyling: between quotes the text stays as
    // it is, but for a quote and a backslash.
    private static string Escape(string text)
    {
        return SecurityElement.Escape("\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"");
    }
}
