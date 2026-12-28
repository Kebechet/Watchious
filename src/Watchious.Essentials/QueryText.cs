namespace Watchious.Essentials;

// The names and values in an address, which System.Web.HttpUtility would bring a whole assembly for.
internal static class QueryText
{
    public static Dictionary<string, string> Read(Uri uri)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in new[] { uri.Query, uri.Fragment })
        {
            foreach (var pair in part.TrimStart('?', '#').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var name = pair.Split('=')[0];
                values[Decode(name)] = Decode(pair[Math.Min(name.Length + 1, pair.Length)..]);
            }
        }

        return values;
    }

    public static Uri Append(Uri uri, IEnumerable<KeyValuePair<string, string>> values)
    {
        var query = string.Join('&', values.Select(value => $"{Uri.EscapeDataString(value.Key)}={Uri.EscapeDataString(value.Value)}"));
        var builder = new UriBuilder(uri);
        builder.Query = builder.Query.Length > 1 ? $"{builder.Query}&{query}" : query;
        return builder.Uri;
    }

    private static string Decode(string text)
    {
        return Uri.UnescapeDataString(text.Replace('+', ' '));
    }
}
