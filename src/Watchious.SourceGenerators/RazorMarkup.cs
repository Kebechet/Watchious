using System;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Watchious.SourceGenerators;

// A .razor file for an analyzer that looks for something in its text.
internal static class RazorMarkup
{
    private static readonly Regex Comment = new(@"@\*.*?\*@|<!--.*?-->", RegexOptions.Singleline);

    // Null for another file.
    public static SourceText? Read(AdditionalText file, CancellationToken cancellationToken)
    {
        return file.Path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase) ? file.GetText(cancellationToken) : null;
    }

    // With spaces for the comments, so that everything else keeps its place.
    public static string WithoutComments(SourceText text)
    {
        return Comment.Replace(text.ToString(), comment => new string(' ', comment.Length));
    }

    public static Location LocationOf(Capture found, AdditionalText file, SourceText text)
    {
        return LocationOf(new TextSpan(found.Index, found.Length), file, text);
    }

    public static Location LocationOf(TextSpan span, AdditionalText file, SourceText text)
    {
        return Location.Create(file.Path, span, text.Lines.GetLinePositionSpan(span));
    }
}
