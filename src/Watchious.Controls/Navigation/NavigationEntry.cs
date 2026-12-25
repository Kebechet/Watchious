using System.Diagnostics.CodeAnalysis;

namespace Watchious.Navigation;

// A page on the stack.
internal sealed class NavigationEntry(
    long id,
    string route,
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type pageType,
    IReadOnlyDictionary<string, object?> parameters,
    StoredPageState? state = null)
{
    public long Id { get; } = id;

    public string Route { get; } = route;

    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type PageType { get; } = pageType;

    public IReadOnlyDictionary<string, object?> Parameters { get; } = parameters;

    public StoredPageState State { get; } = state ?? new StoredPageState();

    // Whether the page, with those above it, is shown for itself (INavigation.PushModalAsync). Set before it is on the stack.
    public bool IsModal { get; set; }

    // Of the page that waits for what this one returns.
    public TaskCompletionSource<object?>? Result { get; init; }

    // False when its route doesn't say all of it: another process has neither the objects it was opened with nor the page that
    // waits for its result.
    public bool CanBeSaved { get; init; } = true;

    public bool IsSamePage(NavigationEntry other)
    {
        return PageType == other.PageType
            && Parameters.Count == other.Parameters.Count
            && Parameters.All(parameter => other.Parameters.TryGetValue(parameter.Key, out var value) && Equals(value, parameter.Value));
    }
}
