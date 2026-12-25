namespace Watchious.Navigation;

// What a route asks for, in the syntax of MAUI's Shell: "/next" opens a page, "//home" does in place of the whole stack, ".." goes
// back, and "../next" opens a page in place of the top one. The generated helpers fit in: $"/{Routes.Home()}", $"..{Routes.Next()}".
internal readonly record struct RouteChange(bool ReplacesStack, int PagesToClose, string? Route)
{
    public static RouteChange Parse(string route)
    {
        if (route.StartsWith("//", StringComparison.Ordinal))
        {
            return new RouteChange(true, 0, "/" + route.TrimStart('/'));
        }

        var pagesToClose = 0;
        var rest = route;
        while (rest == ".." || rest.StartsWith("../", StringComparison.Ordinal))
        {
            pagesToClose++;
            rest = rest[2..].TrimStart('/');
        }

        return pagesToClose == 0 ? new RouteChange(false, 0, route) : new RouteChange(false, pagesToClose, rest.Length == 0 ? null : "/" + rest);
    }
}
