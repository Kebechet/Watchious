namespace Watchious.SourceGenerators;

// Each diagnostic's part of docs/troubleshooting.md, where its cause and its fix are.
internal static class HelpLinks
{
    public static string For(string id)
    {
        return "https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md#" + id.ToLowerInvariant();
    }
}
