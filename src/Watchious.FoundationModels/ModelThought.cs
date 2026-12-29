using Microsoft.Extensions.AI;

namespace Watchious.FoundationModels;

// What the model thought before it called a function. The framework gives it back to the model with the function's result.
internal sealed record ModelThought(string Text, string? Signature)
{
    // Another model's signature means nothing to this one.
    private const string Prefix = "apple:";

    public TextReasoningContent CreateContent()
    {
        return new TextReasoningContent(Text) { ProtectedData = Prefix + Signature };
    }

    public static ModelThought? Read(TextReasoningContent content)
    {
        if (content.ProtectedData is null || !content.ProtectedData.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var signature = content.ProtectedData[Prefix.Length..];
        return new ModelThought(content.Text, signature.Length == 0 ? null : signature);
    }
}
