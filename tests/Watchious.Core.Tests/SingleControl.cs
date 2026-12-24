using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;

namespace Watchious.Core.Tests;

// What a page with nothing but one control sends to the host.
internal static class SingleControl
{
    public static async Task<UiNode> RenderAsync(Type type, Dictionary<string, object?> parameters)
    {
        RenderFragment content = builder =>
        {
            builder.OpenComponent(0, type);
            builder.AddMultipleAttributes(1, parameters!);
            builder.CloseComponent();
        };
        var appBuilder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        appBuilder.Services.AddSingleton(content);
        await using var app = appBuilder.Build();
        var host = new RecordingHost();
        await app.StartAsync(host);
        host.Errors.ShouldBeEmpty();
        var control = host.LastTree.Descendants().Last(node => node.Type is not ("#text" or "Page" or "NavigationStack"));
        control.Type.Split('.')[^1].ShouldBe(type.Name);
        return control;
    }
}
