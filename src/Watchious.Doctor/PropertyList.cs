using System.Security;

namespace Watchious.Doctor;

internal static class PropertyList
{
    /// <summary>A dictionary of texts, which a .strings file can be too.</summary>
    public static string CreateTexts(IEnumerable<KeyValuePair<string, string>> texts)
    {
        return Create(string.Concat(texts.Select(text => $"""
                <key>{SecurityElement.Escape(text.Key)}</key>
                <string>{SecurityElement.Escape(text.Value)}</string>

            """)));
    }

    /// <param name="content">The dictionary's entries, as XML with an indentation of four and a line break at the end.</param>
    public static string Create(string content)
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
