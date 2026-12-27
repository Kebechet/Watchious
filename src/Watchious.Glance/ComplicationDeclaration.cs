namespace Watchious.Glance;

// The names in the project's <WatchiousComplication Types="..." />.
internal enum ComplicationType
{
    ShortText,
    LongText,
    RangedValue,
    GoalProgress,
    Icon,
}

// A complication of the app's project. The watch knows its complications without starting the app, so they are in the build.
internal sealed record ComplicationDeclaration(string Id, IReadOnlyList<ComplicationType> Types)
{
    // From Kebechet.Watchious.Glance.targets, such as steps:ShortText+RangedValue,heart:Icon. Null where nothing was built with it,
    // as in a test.
    public static IReadOnlyList<ComplicationDeclaration>? All { get; } = Read(AppContext.GetData("Watchious.Complications") as string);

    // For the pages that draw it. The first type of a watch face's stands for a complication that nothing is known of.
    public static IReadOnlyList<string> NamesOfTypes(IReadOnlyList<ComplicationDeclaration>? declarations, string id)
    {
        var types = declarations?.FirstOrDefault(declaration => declaration.Id == id)?.Types ?? [ComplicationType.ShortText];
        return [.. types.Select(type => type.ToString())];
    }

    public static IReadOnlyList<ComplicationDeclaration>? Read(string? declarations)
    {
        return declarations?
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(declaration => declaration.Split(':'))
            .Select(parts => new ComplicationDeclaration(parts[0], [.. parts[1].Split('+').Select(Enum.Parse<ComplicationType>)]))
            .ToArray();
    }
}
