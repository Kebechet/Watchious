using System.Security;

namespace Watchious.Doctor.Glance;

/// <summary>
/// The services, their classes and their texts. The rest is in the library: WatchiousComplicationService.java and WatchiousCardService.kt.
/// </summary>
internal static class WearOSGlanceFiles
{
    // The library's package, whose classes they extend.
    public const string Package = "com.kebechet.watchious.glance";

    public static IReadOnlyDictionary<string, string> Create(GlanceSettings settings)
    {
        var files = new Dictionary<string, string>
        {
            ["services.xml"] = CreateReceiver() + string.Concat(settings.Declarations.Select(item => CreateService(item, settings.AppIcon))),
        };
        foreach (var item in settings.Declarations)
        {
            files[$"java/{Package.Replace('.', '/')}/{ClassOf(item)}.java"] = CreateClass(item);
        }

        foreach (var language in settings.Languages)
        {
            files[$"res/{FolderOf(language, settings.NeutralLanguage)}/watchious_glance.xml"] = CreateTexts(settings.Declarations.Select(item => settings.Translate(item, language)));
        }

        files["tiles.txt"] = string.Concat(settings.Declarations.Where(item => item.IsCard && item.PreviewImage is null).SelectMany(card => ListPictures(card, settings)));
        return files;
    }

    // In the services' process, where it asks for new data: WatchiousGlanceUpdates.java.
    private static string CreateReceiver()
    {
        return $"""
                <receiver android:name="{Package}.WatchiousGlanceUpdates" android:process=":glance" android:exported="false" />

            """;
    }

    private static string CreateService(GlanceItem item, string? appIcon)
    {
        var image = item.Image ?? appIcon;
        var icon = image is null ? "" : $" android:icon=\"@drawable/{SecurityElement.Escape(image)}\"";
        return item.IsCard ? CreateTileService(item, icon) : CreateComplicationService(item, icon);
    }

    // https://developer.android.com/training/wearables/complications/exposing-data
    private static string CreateComplicationService(GlanceItem complication, string icon)
    {
        return $"""
                <service android:name="{Package}.{ClassOf(complication)}" android:process=":glance" android:exported="true"
                         android:label="@string/{TextOf(complication, "title")}"{icon}
                         android:permission="com.google.android.wearable.permission.BIND_COMPLICATION_PROVIDER">
                  <intent-filter>
                    <action android:name="android.support.wearable.complications.ACTION_COMPLICATION_UPDATE_REQUEST" />
                  </intent-filter>
                  <meta-data android:name="android.support.wearable.complications.SUPPORTED_TYPES" android:value="{string.Join(',', complication.Types.Select(TypeOf))}" />
                  <meta-data android:name="android.support.wearable.complications.UPDATE_PERIOD_SECONDS" android:value="0" />
                </service>

            """;
    }

    // https://developer.android.com/training/wearables/tiles/get_started
    private static string CreateTileService(GlanceItem card, string icon)
    {
        return $"""
                <service android:name="{Package}.{ClassOf(card)}" android:process=":glance" android:exported="true"
                         android:label="@string/{TextOf(card, "title")}" android:description="@string/{TextOf(card, "description")}"{icon}
                         android:permission="com.google.android.wearable.permission.BIND_TILE_PROVIDER">
                  <intent-filter>
                    <action android:name="androidx.wear.tiles.action.BIND_TILE_PROVIDER" />
                  </intent-filter>
                  <meta-data android:name="androidx.wear.tiles.PREVIEW" android:resource="@drawable/{SecurityElement.Escape(card.PreviewImage ?? TextOf(card, "preview"))}" />
                </service>

            """;
    }

    // What the Watchious.Images tool draws for the watch's list of Tiles (TilePicture.cs): the file, the texts, the ring's value and the icon.
    private static IEnumerable<string> ListPictures(GlanceItem card, GlanceSettings settings)
    {
        foreach (var language in settings.Languages)
        {
            var isNeutral = language == settings.NeutralLanguage;
            var item = settings.Translate(card, language);
            if (isNeutral || item.Title != card.Title || item.PreviewText != card.PreviewText)
            {
                var folder = isNeutral ? "drawable-nodpi" : $"drawable-b+{language.Replace('-', '+')}-nodpi";
                string?[] fields = [$"{folder}/{TextOf(card, "preview")}.png", item.Title, item.PreviewText, item.PreviewValue, item.Icon, item.MaterialIcon, item.Image];
                yield return string.Join('\t', fields) + "\n";
            }
        }
    }

    // values-b+pt+BR is Android's form for every language.
    public static string FolderOf(string language, string neutralLanguage)
    {
        return language == neutralLanguage ? "values" : "values-b+" + language.Replace('-', '+');
    }

    public static string ClassOf(GlanceItem item)
    {
        return $"{(item.IsCard ? "Card" : "Complication")}_{item.Id}";
    }

    private static string TextOf(GlanceItem item, string text)
    {
        return $"watchious_{(item.IsCard ? "card" : "complication")}_{item.Id}_{text}";
    }

    public static string TypeOf(string type)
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

    private static string CreateClass(GlanceItem item)
    {
        return $$"""
            package {{Package}};

            public final class {{ClassOf(item)}} extends {{(item.IsCard ? "WatchiousCardService" : "WatchiousComplicationService")}} {
                public {{ClassOf(item)}}() {
                    super("{{item.Id}}");
                }
            }

            """;
    }

    // A complication draws its preview from its data. A Tile's is a picture, and it has a description.
    private static string CreateTexts(IEnumerable<GlanceItem> items)
    {
        var texts = items.Select(item => $"""
              <string name="{TextOf(item, "title")}" formatted="false">{Escape(item.Title!)}</string>
              <string name="{TextOf(item, item.IsCard ? "description" : "preview")}" formatted="false">{Escape(item.IsCard ? item.Description ?? item.Title! : item.CreatePreview())}</string>

            """);
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <resources>
            {string.Concat(texts)}</resources>

            """;
    }

    // https://developer.android.com/guide/topics/resources/string-resource#FormattingAndStyling: between quotes the text stays as
    // it is, but for a quote and a backslash.
    public static string Escape(string text)
    {
        return SecurityElement.Escape("\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"");
    }
}
