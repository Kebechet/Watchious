using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Watchious.Core.Tests;

// A .razor file as the Razor SDK passes it to generators and analyzers.
internal sealed class RazorText(string path, string text) : AdditionalText
{
    public override string Path => path;

    public override SourceText GetText(CancellationToken cancellationToken = default)
    {
        return SourceText.From(text);
    }
}
