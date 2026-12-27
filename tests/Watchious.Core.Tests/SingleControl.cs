using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Controls.Shapes;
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
        if (type == typeof(RadioButton))
        {
            var button = content;
            content = builder =>
            {
                builder.OpenComponent<RadioButtonGroup<string>>(0);
                builder.AddComponentParameter(1, nameof(RadioButtonGroup<string>.ChildContent), button);
                builder.CloseComponent();
            };
        }

        var appBuilder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        appBuilder.Services.AddSingleton(content);
        await using var app = appBuilder.Build();
        var host = new RecordingHost();
        await app.StartAsync(host);
        host.Errors.ShouldBeEmpty();
        var control = type.IsSubclassOf(typeof(NativeView)) ? nameof(NativeView)
            : type.IsSubclassOf(typeof(Shape)) ? nameof(Shape)
            : parameters.ContainsValue(ScrollOrientation.Horizontal) ? "HorizontalScrollView"
            : type.Name;
        return host.LastTree.Descendants().Single(node => node.Type.Split('.')[^1] == control);
    }
}
