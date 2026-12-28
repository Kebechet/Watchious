using System.ComponentModel;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Shouldly;
using Watchious.ActivityRecognition;
using Watchious.Audio;
using Watchious.Authentication;
using Watchious.Bluetooth;
using Watchious.Controls;
using Watchious.Controls.Maps;
using Watchious.Essentials;
using Watchious.FoundationModels;
using Watchious.Glance;
using Watchious.Health;
using Watchious.InAppBilling;
using Watchious.Maps;
using Watchious.Hosting;
using Watchious.Media;
using Watchious.Messaging;
using Watchious.Push;
using Xunit;
using IComponent = Microsoft.AspNetCore.Components.IComponent;

namespace Watchious.Core.Tests;

// What the reference site (docs/reference, .github/scripts/reference-site.py) needs for each control and service. The script checks it too, but only at
// the end of a pull request's jobs.
public class ReferenceSiteTests
{
    // The app gives a NativeView a view of its own, a Map's streets come from the internet, the watch's media controls show what plays, and Apple draws its
    // own button.
    private static readonly Type[] WithoutExample = [typeof(NativeView), typeof(Map), typeof(Pin), typeof(Polyline), typeof(Apple.NowPlayingView), typeof(AppleSignInButton)];

    private static readonly Type[] Controls = [.. typeof(Button).Assembly.GetExportedTypes().Concat(typeof(Map).Assembly.GetExportedTypes())
        .Concat(typeof(AppleSignInButton).Assembly.GetExportedTypes())
        .Where(type => type.IsAssignableTo(typeof(IComponent)) && !type.IsAbstract)
        .Except(WithoutExample)];

    private static readonly string Root = HostCoverageTests.FindRepositoryRoot();
    private static readonly string Folder = Path.Combine(Root, "artifacts", "examples");

    public static TheoryData<string> Names => [.. Controls.Select(Name)];

    // The renderer's messages go to artifacts/examples, from where the two hosts draw the example for the site, with their checks of the sample's
    // pages (PagesTest.kt, PagesCheck.swift).
    [Theory]
    [MemberData(nameof(Names))]
    public async Task EveryControl_HasAnExample(string name)
    {
        // Arrange
        var page = typeof(ReferenceSiteTests).Assembly.GetType($"Watchious.Core.Tests.Examples.{name}Example");
        page.ShouldNotBeNull($"Write Examples/{name}Example.razor, a short page that shows the control for the reference site.");
        var create = typeof(ReferenceSiteTests).GetMethod(nameof(CreateApp), BindingFlags.NonPublic | BindingFlags.Static)!;
        var host = new GoldenHost(name);

        // Act
        await using var app = (WatchiousApp)create.MakeGenericMethod(page).Invoke(null, null)!;
        await app.StartAsync(host);
        await app.SettleAsync(Task.CompletedTask);

        // Assert
        host.Errors.ShouldBeEmpty();
        Directory.CreateDirectory(Folder);
        await File.WriteAllTextAsync(Path.Combine(Folder, $"{name}.golden"), host.Text, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void EveryControlAndService_IsInATable()
    {
        // Arrange
        var readme = File.ReadAllText(Path.Combine(Root, "README.md"));
        var services = readme + File.ReadAllText(Path.Combine(Root, "docs", "reference", "services.md"));
        Type[] packages = [typeof(Button), typeof(IHaptics), typeof(IHealthService), typeof(IPhoneMessaging), typeof(IPushNotifications), typeof(IComplications), typeof(IActivityRecognition), typeof(IBluetooth), typeof(IAudioManager), typeof(IMediaPlayer), typeof(IPrivateCloudCompute), typeof(IInAppBilling), typeof(IAppleSignInAuthenticator), typeof(IMap)];

        // Act
        var controls = Controls.Concat(WithoutExample).Select(control => ShortName(control));
        // The site leaves out what an editor doesn't offer: the interface of the generated routes.
        var interfaces = packages.SelectMany(package => package.Assembly.GetExportedTypes())
            .Where(type => type.IsInterface && type.GetCustomAttribute<EditorBrowsableAttribute>() is null)
            .Select(type => type.Name);

        // Assert
        controls.Where(name => !Regex.IsMatch(readme, $@"^\| ✅ [^|(]*`{Regex.Escape(name)}`", RegexOptions.Multiline))
            .ShouldBeEmpty("They need a row in the README's table of the controls.");
        interfaces.Where(name => !Regex.IsMatch(services, $"^(\\| [^|(]*|- )`{name}`", RegexOptions.Multiline))
            .ShouldBeEmpty("They need a row in the README's table of the services or a line in docs/reference/services.md.");
    }

    // Wear.CurvedText's is WearCurvedTextExample.
    private static string Name(Type control) =>
        ShortName(control).Replace(".", "");

    private static string ShortName(Type control) =>
        control.FullName!.Split('`')[0].Replace("Watchious.Controls.", "").Replace("Watchious.Authentication.", "")
            .Replace("Shapes.", "").Replace("Charts.", "").Replace("Maps.", "").Replace('+', '.');

    private static WatchiousApp CreateApp<TPage>()
        where TPage : IComponent =>
        WatchiousApp.CreateBuilder().UseWatchiousApp<TPage>().Build();
}
