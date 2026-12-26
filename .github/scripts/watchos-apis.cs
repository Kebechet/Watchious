#:property PublishAot=false
#:package Mono.Cecil@0.11.6

// Writes src/Watchious.SourceGenerators/MissingOnWatchOS.txt: the C# bindings of .NET for iOS that stand for an iPhone API that an
// Apple Watch doesn't have. MissingOnWatchOSAnalyzer warns about their use.
//
// dotnet run .github/scripts/watchos-apis.cs -- <declarations of iphoneos> <declarations of watchos> <Microsoft.iOS.dll> <table>
//
// apple-declarations.sh prints the declarations. .NET for iOS names the Objective-C class, protocol or method behind each C# one in
// an attribute. What Apple's iPhone headers don't have either, such as a class written in Swift, isn't in the table. A C# method
// without the attribute, such as one that returns a Task, is there by its name when it only calls methods that a watch lacks. That takes
// the Microsoft.iOS.dll that apps run with (packs/Microsoft.iOS.Runtime.ios.*), as the one they are compiled with has no code.
using System.Text.RegularExpressions;
using Mono.Cecil;

var iPhone = Sdk.Read(args[0]);
var watch = Sdk.Read(args[1]);
var phoneOnlyFrameworks = iPhone.Frameworks.Except(watch.Frameworks, StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);
var frameworks = new SortedSet<string>(StringComparer.Ordinal);
var types = new SortedSet<string>(StringComparer.Ordinal);
var methods = new SortedSet<string>(StringComparer.Ordinal);
foreach (var type in ModuleDefinition.ReadModule(args[2]).GetTypes().Where(type => type.IsPublic || type.IsNestedPublic))
{
    var framework = (type.DeclaringType ?? type).Namespace;
    var name = type.FullName.Replace('/', '.');
    var protocol = ProtocolName(type);
    var registered = FirstArgument(type, "RegisterAttribute");
    if (phoneOnlyFrameworks.Contains(framework))
    {
        frameworks.Add(framework + ".*");
    }
    else if (protocol is not null)
    {
        if (iPhone.HasProtocol(protocol) && !watch.HasProtocol(protocol))
        {
            types.Add(name);
        }
    }
    else if (registered is not null && iPhone.HasClass(registered))
    {
        if (!watch.HasClass(registered))
        {
            types.Add(name);
            continue;
        }

        var missing = new HashSet<MethodDefinition>();
        foreach (var method in type.Methods)
        {
            var export = FirstArgument(method, "ExportAttribute");
            var selector = (method.IsStatic ? "+" : "-") + export;
            if (export is not null && iPhone.HasMethod(registered, selector) && !watch.HasMethod(registered, selector))
            {
                missing.Add(method);
                if (IsForApps(method))
                {
                    methods.Add($"{name} {selector}");
                }
            }
        }

        var wrappers = type.Methods.Where(method => !method.IsConstructor && CallsOnly(method, missing)).ToHashSet();
        foreach (var overloads in type.Methods.Where(IsForApps).GroupBy(method => method.Name))
        {
            if (overloads.Any(wrappers.Contains) && overloads.All(method => wrappers.Contains(method) || missing.Contains(method)))
            {
                methods.Add($"{name}.{overloads.Key}");
            }
        }
    }
}

File.WriteAllLines(args[3], ["# What .NET for iOS has in C# but an Apple Watch doesn't have, written by .github/scripts/watchos-apis.cs.", .. frameworks, .. types, .. methods]);
Console.WriteLine($"{frameworks.Count} frameworks, {types.Count} types and {methods.Count} methods");

static bool IsForApps(MethodDefinition method)
{
    return method.IsPublic || method.IsFamily;
}

// Whether a method without an Objective-C one of its own calls some of the missing ones and no other.
static bool CallsOnly(MethodDefinition method, HashSet<MethodDefinition> missing)
{
    if (!method.HasBody || FirstArgument(method, "ExportAttribute") is not null)
    {
        return false;
    }

    var called = method.Body.Instructions
        .Select(instruction => instruction.Operand as MethodReference)
        .Where(reference => reference is not null && reference.DeclaringType.Scope == method.DeclaringType.Scope)
        .Select(reference => reference!.Resolve())
        .Where(other => other is not null && FirstArgument(other, "ExportAttribute") is not null)
        .ToList();
    return called.Count > 0 && called.All(missing.Contains);
}

static string? FirstArgument(ICustomAttributeProvider provider, string attribute)
{
    return provider.CustomAttributes.FirstOrDefault(candidate => candidate.AttributeType.Name == attribute)?.ConstructorArguments.FirstOrDefault().Value as string;
}

// An interface's attribute names its protocol. The class that an app derives from for the same protocol has the protocol's name.
static string? ProtocolName(TypeDefinition type)
{
    var attribute = type.CustomAttributes.FirstOrDefault(candidate => candidate.AttributeType.Name == "ProtocolAttribute");
    return attribute is null ? null : attribute.Properties.FirstOrDefault(property => property.Name == "Name").Argument.Value as string ?? type.Name;
}

// What the headers of an SDK declare. Each class, protocol and method is there with whether an app may use it.
internal sealed class Sdk
{
    // "|-ObjCInterfaceDecl 0x7f <line:150:1, line:875:2> line:150:12 CLLocationManager". "@class CLBeacon;" has a single line.
    private static readonly Regex Declaration = new(@"^\|-ObjC(?<kind>Interface|Protocol|Category)Decl (?<range>.*) (?<name>\S+)$", RegexOptions.Compiled);
    private static readonly Regex SeveralLines = new(@", line:\d+:\d+> ", RegexOptions.Compiled);
    // The superclass of a class, or the class that a category adds to.
    private static readonly Regex Class = new(@"^\| [|`]-(?<super>super )?ObjCInterface \S+ '(?<name>\w+)'", RegexOptions.Compiled);
    // A property has its getter and setter as methods of their own. CLLocationManager has an old property locationServicesEnabled
    // that a watch lacks and a class method of that name that it has, so the "+" or "-" is a part of the name here.
    private static readonly Regex Method = new(@"^\| [|`]-ObjCMethodDecl [^']* (?<kind>[-+]) (?<selector>\S+) '", RegexOptions.Compiled);
    private static readonly Regex OwnAttribute = new(@"^\| [|`]-AvailabilityAttr ", RegexOptions.Compiled);
    private static readonly Regex MemberAttribute = new(@"^\| [| ] [|`]-AvailabilityAttr ", RegexOptions.Compiled);

    private readonly Dictionary<string, bool> _classes = [];
    private readonly Dictionary<string, bool> _protocols = [];
    private readonly Dictionary<string, string> _superclasses = [];
    private readonly Dictionary<(string Owner, string Selector), bool> _methods = [];
    private readonly HashSet<string> _availableSelectors = [];

    public HashSet<string> Frameworks { get; } = [];

    public bool HasClass(string name)
    {
        return _classes.GetValueOrDefault(name);
    }

    public bool HasProtocol(string name)
    {
        return _protocols.GetValueOrDefault(name);
    }

    public bool HasMethod(string className, string selector)
    {
        for (string? owner = className; owner is not null; owner = _superclasses.GetValueOrDefault(owner))
        {
            if (_methods.TryGetValue((owner, selector), out var isAvailable))
            {
                return isAvailable;
            }
        }

        // A method of a protocol that the class or a superclass has.
        return _availableSelectors.Contains(selector);
    }

    public static Sdk Read(string path)
    {
        var sdk = new Sdk();
        var kind = "";
        var owner = "";
        var selector = "";
        var isCategoryAvailable = true;
        foreach (var line in File.ReadLines(path))
        {
            var other = Class.Match(line);
            var method = Method.Match(line);
            if (line.StartsWith("@@ "))
            {
                sdk.Frameworks.Add(line[3..]);
            }
            else if (line.StartsWith("|-"))
            {
                var declaration = Declaration.Match(line);
                (kind, owner, selector) = (declaration.Groups["kind"].Value, declaration.Groups["name"].Value, "");
                isCategoryAvailable = true;
                if (SeveralLines.IsMatch(line))
                {
                    sdk.Declare(kind, owner);
                }
            }
            else if (kind == "")
            {
                continue;
            }
            else if (other.Success)
            {
                if (other.Groups["super"].Success)
                {
                    sdk._superclasses[owner] = other.Groups["name"].Value;
                }
                else if (kind == "Category")
                {
                    owner = other.Groups["name"].Value;
                }
            }
            else if (line.Contains("-ObjCPropertyDecl "))
            {
                selector = "";
            }
            else if (method.Success)
            {
                selector = method.Groups["kind"].Value + method.Groups["selector"].Value;
                sdk.Declare(kind, owner);
                sdk._methods.TryAdd((owner, selector), isCategoryAvailable);
            }
            else if (OwnAttribute.IsMatch(line))
            {
                // It comes before the methods.
                isCategoryAvailable = kind != "Category";
                sdk.MakeUnavailable(kind, owner);
            }
            else if (selector != "" && MemberAttribute.IsMatch(line))
            {
                sdk._methods[(owner, selector)] = false;
            }
        }

        sdk._availableSelectors.UnionWith(sdk._methods.Where(method => method.Value).Select(method => method.Key.Selector));
        return sdk;
    }

    private void Declare(string kind, string name)
    {
        KindOf(kind)?.TryAdd(name, true);
    }

    private void MakeUnavailable(string kind, string name)
    {
        var owners = KindOf(kind);
        if (owners is not null)
        {
            owners[name] = false;
        }
    }

    private Dictionary<string, bool>? KindOf(string kind)
    {
        return kind switch
        {
            "Interface" => _classes,
            "Protocol" => _protocols,
            _ => null,
        };
    }
}
