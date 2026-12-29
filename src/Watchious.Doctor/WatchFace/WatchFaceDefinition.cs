using System.Xml;
using System.Xml.Linq;
using Watchious.Doctor.Glance;

namespace Watchious.Doctor.WatchFace;

/// <summary>
/// One of the face's files in the Watch Face Format. Only the names of the app's own complications change in it: primaryProvider="steps"
/// stands for the service that WearOSGlanceFiles writes for the complication.
/// </summary>
internal static class WatchFaceDefinition
{
    /// <summary>Null after a problem.</summary>
    public static string? Read(string path, WatchFaceSettings settings, List<WatchFaceProblem> problems)
    {
        XDocument document;
        try
        {
            document = XDocument.Load(path, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
        }
        catch (XmlException exception)
        {
            problems.Add(new WatchFaceProblem(exception.Message, path, exception.LineNumber));
            return null;
        }

        var before = problems.Count;
        // https://developer.android.com/training/wearables/wff/complication/default-provider-policy
        foreach (var policy in document.Descendants("DefaultProviderPolicy"))
        {
            NameComplication(policy, "primaryProvider", settings, path, problems);
            NameComplication(policy, "secondaryProvider", settings, path, problems);
        }

        return problems.Count > before ? null : $"{document.Declaration}{document.ToString(SaveOptions.DisableFormatting)}";
    }

    // Another app's is a component, such as com.example/com.example.StepsService.
    private static void NameComplication(XElement policy, string attribute, WatchFaceSettings settings, string path, List<WatchFaceProblem> problems)
    {
        var provider = policy.Attribute(attribute);
        if (provider is null || provider.Value.Contains('/'))
        {
            return;
        }

        var complication = settings.Complications.FirstOrDefault(item => item.Id == provider.Value);
        if (complication is null)
        {
            var known = settings.Complications.Count == 0 ? "It has none" : $"It has {string.Join(", ", settings.Complications.Select(item => item.Id))}";
            AddProblem($"the {attribute} \"{provider.Value}\" isn't a WatchiousComplication of the app's project. {known}. Another app's is written as package/class.");
            return;
        }

        var type = policy.Attribute(attribute + "Type")?.Value;
        var types = complication.Types.Select(TypeOf).ToList();
        if (type is not null && !types.Contains(type))
        {
            AddProblem($"the complication \"{complication.Id}\" has no type {type}, so the face would show another one in its place. Its Types in the project are {string.Join(", ", types)} here.");
            return;
        }

        provider.Value = $"{settings.AppPackage}/{WearOSGlanceFiles.Package}.{WearOSGlanceFiles.ClassOf(complication)}";

        void AddProblem(string text)
        {
            problems.Add(new WatchFaceProblem(text, path, ((IXmlLineInfo)policy).LineNumber));
        }
    }

    private static string TypeOf(string type)
    {
        return type == "Icon" ? "MONOCHROMATIC_IMAGE" : WearOSGlanceFiles.TypeOf(type);
    }
}
