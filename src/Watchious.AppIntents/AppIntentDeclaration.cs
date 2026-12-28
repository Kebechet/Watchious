namespace Watchious.AppIntents;

// An intent of the app's project. The watch knows an app's intents without starting it, so they are in the build.
internal sealed record AppIntentDeclaration(string Id, bool OpensApp, bool StartsWorkout = false)
{
    // From Kebechet.Watchious.AppIntents.targets, such as start_run:true:StartWorkout,add_water:false:. Null where nothing was built with it, as in a test.
    public static IReadOnlyList<AppIntentDeclaration>? All { get; } = Read(AppContext.GetData("Watchious.AppIntents") as string);

    public static IReadOnlyList<AppIntentDeclaration>? Read(string? declarations)
    {
        return declarations?
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(declaration => declaration.Split(':'))
            .Select(parts => new AppIntentDeclaration(parts[0], parts[1] == "true", parts[2] == "StartWorkout"))
            .ToArray();
    }
}
