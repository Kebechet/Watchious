using Microsoft.Extensions.AI;

namespace Watchious.FoundationModels;

// A text or a picture, in the order in which the app has them.
internal sealed record ModelContent
{
    public string? Text { get; init; }

    // A file such as a JPEG or PNG.
    public ReadOnlyMemory<byte>? Picture { get; init; }

    // The model can call the picture by it.
    public string? Name { get; init; }

    // Null without a picture: then the text says everything.
    public static IReadOnlyList<ModelContent>? ReadPictures(IEnumerable<AIContent> contents)
    {
        var parts = contents.Where(content => content is TextContent or DataContent).Select(Read).ToList();
        return parts.Exists(part => part.Picture is not null) ? parts : null;
    }

    private static ModelContent Read(AIContent content)
    {
        if (content is TextContent)
        {
            return new ModelContent { Text = ((TextContent)content).Text };
        }

        var data = (DataContent)content;
        return data.HasTopLevelMediaType("image")
            ? new ModelContent { Picture = data.Data, Name = data.Name }
            : throw new NotSupportedException($"Private Cloud Compute can read texts and pictures, but no {data.MediaType}.");
    }
}
