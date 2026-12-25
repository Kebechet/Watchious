using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace Watchious.Navigation;

// Reads the query string of a route for the [Parameter] properties of its page. Names that the page doesn't have are left out, as in
// Blazor, and of a name that comes twice the first value counts.
internal static class QueryString
{
    // The values by the names of the page's properties. False, with the problem, when a value doesn't fit.
    public static bool TryRead(
        string route,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type pageType,
        Dictionary<string, object?> parameters,
        [NotNullWhen(false)] out string? problem)
    {
        problem = null;
        var address = route.Split('#')[0];
        var start = address.IndexOf('?');
        if (start < 0)
        {
            return true;
        }

        foreach (var pair in address[(start + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            var name = Decode(separator < 0 ? pair : pair[..separator]);
            var text = separator < 0 ? "" : Decode(pair[(separator + 1)..]);
            var property = FindProperty(pageType, name);
            if (property is null || parameters.GetValueOrDefault(property.Name) is not null)
            {
                continue;
            }

            // Blazor fills this one from the address of the browser, of which there is one, while each page on the stack has a route.
            if (property.IsDefined(typeof(SupplyParameterFromQueryAttribute)))
            {
                problem = $"{pageType.Name}.{property.Name} has [SupplyParameterFromQuery], which needs a browser. With [Parameter] alone it gets its value from the route \"{route}\".";
                return false;
            }

            if (!TryConvert(text, property.PropertyType, out var value))
            {
                problem = $"The route \"{route}\" has \"{text}\" for {pageType.Name}.{property.Name}, which isn't a {property.PropertyType}.";
                return false;
            }

            parameters[property.Name] = value;
        }

        return true;
    }

    private static PropertyInfo? FindProperty([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type pageType, string name)
    {
        return pageType.GetProperties().FirstOrDefault(property =>
        {
            var query = property.GetCustomAttribute<SupplyParameterFromQueryAttribute>();
            return string.Equals(query?.Name ?? property.Name, name, StringComparison.OrdinalIgnoreCase)
                && (query is not null || property.IsDefined(typeof(ParameterAttribute)));
        });
    }

    private static bool TryConvert(string text, Type type, out object? value)
    {
        var valueType = Nullable.GetUnderlyingType(type);
        if (valueType is not null && text.Length == 0)
        {
            value = null;
            return true;
        }

        value = RouteValue.Parse(valueType ?? type, text);
        return value is not null;
    }

    private static string Decode(string text)
    {
        return Uri.UnescapeDataString(text.Replace('+', ' '));
    }
}
