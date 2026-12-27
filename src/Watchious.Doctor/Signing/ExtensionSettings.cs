namespace Watchious.Doctor.Signing;

/// <summary>An extension in the watch app, such as the one with its complications and widgets (Watchious.Sdk.watchOS.Extensions.targets).</summary>
/// <param name="Provision">Its CodesignProvision.</param>
/// <param name="Entitlements">Its entitlements, a property list.</param>
public sealed record ExtensionSettings(string BundleIdentifier, string? Provision, string? Entitlements)
{
    public const string ProvisionProperty = "the CodesignProvision of the WatchiousWatchOSExtension";

    /// <summary>The three with tabs between them.</summary>
    public static ExtensionSettings Parse(string line)
    {
        var fields = line.Split('\t');
        return new ExtensionSettings(fields[0], Field(fields, 1), Field(fields, 2));
    }

    private static string? Field(string[] fields, int index)
    {
        return fields.Length > index && fields[index].Length > 0 ? fields[index] : null;
    }
}
