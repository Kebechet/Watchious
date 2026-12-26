using System.Reflection.Metadata;
using Watchious.Hosting;

[assembly: MetadataUpdateHandler(typeof(HotReload))]

namespace Watchious.Hosting;

// Counts the changes that Hot Reload (dotnet watch, or an IDE) made to the running app's code, for what was made from the code
// before them. .NET calls ClearCache of every assembly first and UpdateApplication, with which Blazor renders the pages again,
// afterwards: https://learn.microsoft.com/dotnet/api/system.reflection.metadata.metadataupdatehandlerattribute
internal static class HotReload
{
    private static int _changes;

    public static int Changes => Volatile.Read(ref _changes);

    internal static void ClearCache(Type[]? updatedTypes)
    {
        Interlocked.Increment(ref _changes);
    }
}
