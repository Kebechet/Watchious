using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Watchious.Protocol;
using Watchious.Samples.Counter.Resources;
using Xunit;

namespace Watchious.Core.Tests;

// Records what the renderer sends for some pages and compares it with tests/golden, which the hosts' own tests replay (see
// GoldenFile). A change of the protocol, the renderer or a control shows up here first.
public class GoldenTests
{
    // Each has a page in GoldenControlPage.
    private static readonly string[] Controls =
    [
        "VStack", "HStack", "ZStack", "Grid", "Spacer", "ViewThatFits", "Label", "Button", "IconButton", "Toggle", "CheckBox", "RadioButton", "TextField", "Editor", "Picker", "DatePicker", "TimePicker", "DurationPicker", "ProgressView", "Image", "DigitalCrownRotation", "Slider", "Stepper", "NativeView",
        "Section", "LabeledContent", "NavigationLink", "Gauge", "ToolbarItem", "SwipeView", "Wear.TimeText", "Wear.CurvedText", "Apple.NowPlayingView",
    ];

    private static readonly Dictionary<string, Func<Task<GoldenHost>>> Scenarios = new Dictionary<string, Func<Task<GoldenHost>>>
    {
        ["list"] = () => RecordRowsAsync("List"),
        ["scroll-view"] = () => RecordRowsAsync("ScrollView"),
        ["list-styles"] = () => RecordStepsAsync<GoldenListStylesPage>("A List in every style, whose rows have backgrounds of their own.", 4),
        ["sections"] = () => RecordStepsAsync<GoldenSectionPage>("Settings in sections that change, come and go.", 5),
        ["virtualize"] = RecordVirtualizeAsync,
        ["scroll"] = RecordScrollAsync,
        ["horizontal-scroll"] = () => RecordStepsAsync<GoldenHorizontalScrollPage>("Rows that scroll to the side, in a List and on a page.", 10),
        ["refresh"] = RecordRefreshAsync,
        ["native-parts"] = () => RecordStepsAsync<GoldenNativePartsPage>("A native view whose parts come, change and go, between other controls and on the whole screen.", 7),
        ["swipe-actions"] = () => RecordStepsAsync<GoldenSwipePage>("Rows with actions beside them, which come, change and go.", 4),
        ["row-buttons"] = () => RecordStepsAsync<GoldenRowButtonsPage>("Buttons in a List's rows: one that is the row, and others that are a part of it.", 2),
        ["choices"] = () => RecordStepsAsync<GoldenChoicesPage>("Check boxes and radio buttons in a List and on a page, some with two parts.", 7),
        ["pickers"] = () => RecordStepsAsync<GoldenPickersPage>("Pickers as wheels and as rows that open their options, in a List, on a page and beside each other.", 7),
        ["shapes"] = () => RecordStepsAsync<GoldenShapesPage>("Each shape, the ways a path gets into a size, lines, rings that move to other values, and shapes in a List.", 6),
        ["date-pickers"] = () => RecordStepsAsync<GoldenDatePickersPage>("Rows that open the watch's own screens for a date, a time and a duration, in a List and on a page.", 4),
        ["button-styles"] = () => RecordStepsAsync<GoldenButtonStylesPage>("Buttons in every style.", 5),
        ["button-content"] = () => RecordStepsAsync<GoldenButtonContentPage>("Buttons with an icon and a second text, small ones, and ones in a List.", 6),
        ["sizes-a"] = () => RecordStepsAsync<GoldenSizesAPage>("Sizes A.", 1),
        ["sizes-b"] = () => RecordStepsAsync<GoldenSizesBPage>("Sizes B.", 1),
        ["sizes-c"] = () => RecordStepsAsync<GoldenSizesCPage>("Sizes C.", 1),
        ["sizes-d"] = () => RecordStepsAsync<GoldenSizesDPage>("Sizes D.", 1),
        ["sizes-e"] = () => RecordStepsAsync<GoldenSizesEPage>("Sizes E.", 1),
        ["layout"] = () => RecordStepsAsync<GoldenLayoutPage>("Grids, a ZStack, Spacers and views that fit, on pages.", 5),
        ["tabs"] = () => RecordStepsAsync<GoldenTabsPage>("A page's tabs, turned by the page.", 6),
        ["toolbar"] = () => RecordStepsAsync<GoldenToolbarPage>("The toolbar items of pages that scroll and of one that doesn't.", 6),
        ["text"] = () => RecordStepsAsync<GoldenTextPage>("Text between controls, in a Label and in an attribute.", 3),
        ["long-text"] = () => RecordStepsAsync<GoldenLongTextPage>("Texts that don't fit in one line.", 4),
        ["text-style"] = () => RecordStepsAsync<GoldenTextStylePage>("How a page styles its texts.", 8),
        ["fonts"] = () => RecordWithFontsAsync<GoldenFontsPage>("Texts in the font that the sample app brings along.", 4),
        ["graphics"] = () => RecordWithFontsAsync<GoldenGraphicsPage>("What C# draws on a canvas: a dial, texts, gradients, clips and turned drawings.", 4),
        ["charts"] = () => RecordStepsAsync<GoldenChartsPage>("Lines, bars, areas, points and rules of charts, with values of every kind.", 6),
        ["images"] = () => RecordStepsAsync<GoldenImagesPage>("An app's image in every aspect, color and size, one from bytes, and one that can't be loaded.", 5),
        ["dates"] = () => RecordStepsAsync<GoldenDatesPage>("A time, a date and timers that have ended.", 3),
        ["timers"] = () => RecordStepsAsync<GoldenTimersPage>("Texts and rings that the watch updates by itself.", 5),
        ["ambient"] = () => RecordStepsAsync<GoldenAmbientPage>("What the hosts draw differently on the dimmed always-on screen.", 6),
        ["animations"] = () => RecordStepsAsync<GoldenAnimationsPage>("A look, a value and a page's background that move to the next one, and controls that come and go.", 3),
        ["motions"] = () => RecordStepsAsync<GoldenMotionsPage>("Controls that are drawn larger, turned and away from their place, and move there or repeat something.", 4),
        ["placeholders"] = () => RecordStepsAsync<GoldenPlaceholdersPage>("What stands for controls while a page loads.", 5),
        ["view"] = () => RecordStepsAsync<GoldenViewPage>("What every control has: space around and in it, its size, how it looks, and its background.", 8),
        ["every-view"] = RecordEveryViewAsync,
        ["text-input"] = () => RecordStepsAsync<GoldenTextInputPage>("Text fields and editors in a List, on a color, and with a height of their own.", 5),
        ["gestures"] = () => RecordStepsAsync<GoldenGesturesPage>("Taps, long presses and swipes on controls that aren't buttons.", 2),
        ["steps"] = () => RecordStepsAsync<GoldenStepsPage>("Sliders and steppers on a page, in a List, alone on a page and beside other controls.", 6),
        ["cards"] = () => RecordStepsAsync<GoldenCardsPage>("Cards with a title, a time, a picture and controls, also in a List and side by side.", 6),
        ["navigation"] = RecordNavigationAsync,
        ["back"] = RecordBackAsync,
        ["modal"] = RecordModalPagesAsync,
        ["page-title"] = RecordPageTitlesAsync,
        ["flow-direction"] = RecordFlowDirectionAsync,
        ["dialog"] = RecordDialogsAsync,
        ["confirmation"] = RecordConfirmationsAsync,
        ["notification-view"] = RecordNotificationViewsAsync,
        ["background"] = RecordBackgroundAsync,
        ["theme"] = RecordThemeAsync,
        ["watchious-texts"] = RecordWatchiousTextsAsync,
        ["failed-batch"] = RecordFailedBatchAsync,
        ["refused-batches"] = () => Task.FromResult(RecordRefusedBatches()),
    }.Concat(Controls.Select(control => KeyValuePair.Create(FileName(control), () => RecordControlAsync(control)))).ToDictionary();

    public static TheoryData<string> ScenarioNames => [.. Scenarios.Keys];

    public static TheoryData<string> FileNames => [.. GoldenFile.Names];

    [Theory]
    [MemberData(nameof(ScenarioNames))]
    public async Task Renderer_SendsWhatIsRecorded(string scenario)
    {
        // Arrange
        // Charts and dates write their times as the computer does.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        // Act
        var host = await Scenarios[scenario]();

        // Assert
        host.Errors.ShouldBeEmpty();
        GoldenFile.Compare(scenario, host.Text).ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(FileNames))]
    public void HostTree_BecomesTheRecordedTree(string name)
    {
        // Arrange
        var tree = new HostTree();
        var batches = GoldenFile.Parse(GoldenFile.Read(name));

        foreach (var batch in batches)
        {
            // Act
            var apply = () => tree.ApplyBuffer(batch.Patches);

            // Assert
            if (batch.Tree.Count == 0)
            {
                apply.ShouldThrow<Exception>();
            }
            else
            {
                apply();
                tree.Root.Describe().TrimEnd('\n').Split('\n').ShouldBe(batch.Tree);
            }
        }

        Scenarios.Keys.ShouldContain(name, "no scenario writes this file any more");
        batches.ShouldNotBeEmpty();
    }

    [Fact]
    public void GoldenFiles_HaveEveryOperation()
    {
        // Act
        var operations = GoldenFile.Names
            .SelectMany(name => GoldenFile.Parse(GoldenFile.Read(name)))
            .Where(batch => batch.Tree.Count > 0)
            .SelectMany(batch => Patch.ReadAll(batch.Patches))
            .Select(patch => patch.Operation)
            .Distinct();

        // Assert
        operations.Order().ShouldBe(Enum.GetValues<PatchOperation>().Order());
    }

    private static string FileName(string control)
    {
        return control.Replace(".", "").ToLowerInvariant();
    }

    private static async Task<GoldenHost> RecordControlAsync(string control)
    {
        var state = new GoldenState { Control = control };
        var host = new GoldenHost($"{control}: with all it can send, without what is optional, and with other values.");
        await using var app = CreateApp<GoldenControlPage>(state);
        await app.StartAsync(host);
        for (state.Step = 1; state.Step < 3; state.Step++)
        {
            await state.RefreshAsync();
        }

        return host;
    }

    private static async Task<GoldenHost> RecordEveryViewAsync()
    {
        var controls = GoldenEveryViewPage.Views.Keys.Order(StringComparer.Ordinal).ToList();
        var state = new GoldenState { Control = controls[0] };
        var host = new GoldenHost("Every control with all that every control has, and then invisible.");
        await using var app = CreateApp<GoldenEveryViewPage>(state);
        host.Comment(state.Control);
        await app.StartAsync(host);
        foreach (var control in controls)
        {
            if (control != state.Control)
            {
                host.Comment(control);
                state.Control = control;
                state.Step = 0;
                await state.RefreshAsync();
            }

            state.Step = 1;
            await state.RefreshAsync();
        }

        return host;
    }

    private static async Task<GoldenHost> RecordRowsAsync(string control)
    {
        var state = new GoldenState { Control = control, Items = ["a", "b!", "c", "d!", "e"] };
        var host = new GoldenHost($"{control}: rows with keys that move, come and go. One with a ! has two elements.");
        await using var app = CreateApp<GoldenListPage>(state);
        await app.StartAsync(host);
        (string Comment, string[] Items)[] steps =
        [
            ("The last row to the top", ["e", "a", "b!", "c", "d!"]),
            ("Turned around", ["d!", "c", "b!", "a", "e"]),
            ("Some go, some come and some move at once", ["f", "a", "g!", "d!", "b!"]),
            ("None left", []),
            ("And again", ["d!", "a"]),
        ];
        foreach (var (comment, items) in steps)
        {
            host.Comment(comment);
            state.Items = [.. items];
            await state.RefreshAsync();
        }

        return host;
    }

    private static async Task<GoldenHost> RecordStepsAsync<TPage>(string title, int steps)
        where TPage : IComponent
    {
        var state = new GoldenState();
        var host = new GoldenHost(title);
        await using var app = CreateApp<TPage>(state);
        await app.StartAsync(host);
        for (state.Step = 1; state.Step < steps; state.Step++)
        {
            await state.RefreshAsync();
        }

        return host;
    }

    private static async Task<GoldenHost> RecordScrollAsync()
    {
        var state = new GoldenState();
        var host = new GoldenHost("What a page scrolls to: rows, controls and the ends of a List and a ScrollView that start at their end, and an item of a long list.");
        await using var app = CreateApp<GoldenScrollPage>(state);
        await app.StartAsync(host);
        for (state.Step = 1; state.Step < 13; state.Step++)
        {
            await state.RefreshAsync();
            if (state.Step == 4)
            {
                await app.DispatchEventAsync(host.Tree.Root.Single("List").Events["scrolledto"], "scrolledto", "2");
            }
        }

        var virtualize = host.Tree.Root.Single("Virtualize");
        await app.DispatchEventAsync(virtualize.Events["range"], "range", "56 59");
        await app.DispatchEventAsync(virtualize.Events["scrolledto"], "scrolledto", "1");
        return host;
    }

    private static async Task<GoldenHost> RecordRefreshAsync()
    {
        var state = new GoldenState();
        var host = new GoldenHost("A List that the user can pull down, which first loads its rows again by itself.");
        await using var app = CreateApp<GoldenRefreshPage>(state);
        await app.StartAsync(host);
        for (state.Step = 1; state.Step < 3; state.Step++)
        {
            await state.RefreshAsync();
        }

        host.Comment("The user pulls the List down");
        await app.DispatchEventAsync(host.Tree.Root.Single("List").Events["refreshing"], "refreshing", null);
        return host;
    }

    private static async Task<GoldenHost> RecordVirtualizeAsync()
    {
        var state = new GoldenState();
        var host = new GoldenHost("The rows near the screen of a long list, whose others have only a place, and a short one outside a List.");
        await using var app = CreateApp<GoldenVirtualizePage>(state);
        await app.StartAsync(host);
        state.Step = 1;
        await state.RefreshAsync();
        state.Step = 2;
        host.Comment("The host shows the rows from 40 to 45");
        await app.DispatchEventAsync(host.Tree.Root.Single("Virtualize").Events["range"], "range", "40 45");
        for (state.Step = 3; state.Step < 5; state.Step++)
        {
            await state.RefreshAsync();
        }

        return host;
    }

    private static async Task<GoldenHost> RecordNavigationAsync()
    {
        var host = new GoldenHost("Pages pushed on each other and gone back from.");
        await using var app = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<NavigationRootPage>()
            .AddRoute<NavigationRootPage>("/")
            .AddRoute<DetailPage>("/detail/{Id:int}")
            .Build();
        await app.StartAsync(host);
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/detail/7");
        await navigation.GoToAsync("/detail/8");
        host.Comment("The host's own back: one page left of three");
        await app.DispatchEventAsync(host.Tree.Root.Single("NavigationStack").Events["back"], "back", "1");
        await navigation.GoToAsync("/detail/9");
        await navigation.GoBackAsync();
        return host;
    }

    private static async Task<GoldenHost> RecordBackAsync()
    {
        var state = new EditorPageState { OnBack = () => Task.FromResult(true) };
        var host = new GoldenHost("A page that decides itself whether the user may go back.");
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<TitledPage>().AddRoute<TitledPage>("/").AddRoute<EditorPage>("/editor");
        builder.Services.AddSingleton(state);
        builder.Services.AddSingleton<TitledPageState>();
        await using var app = builder.Build();
        await app.StartAsync(host);
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/editor");
        host.Comment("Asked, and stays");
        await app.DispatchEventAsync(host.Tree.Root.Descendants().Last(node => node.Type == "Page").Events["backpressed"], "backpressed", null);
        host.Comment("Back turned off, and on again");
        state.Page!.IsBackEnabled = false;
        state.Page.IsBackEnabled = true;
        host.Comment("The user has left the page, which the app doesn't allow");
        navigation.Navigating += Cancel;
        await app.DispatchEventAsync(host.Tree.Root.Single("NavigationStack").Events["back"], "back", "1");
        navigation.Navigating -= Cancel;
        return host;

        static void Cancel(object? sender, NavigatingEventArgs args)
        {
            args.Cancel();
        }
    }

    private static async Task<GoldenHost> RecordModalPagesAsync()
    {
        var state = new GoldenState();
        var host = new GoldenHost("Modal pages: one with a page opened on it, and another that asks before it closes.");
        var builder = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<GoldenModalPage>()
            .AddRoute<GoldenModalPage>("/{Name?}")
            .AddRoute<EditorPage>("/editor")
            .ConfigureTheme(theme => theme.Primary = Colors.Orange);
        builder.Services.AddSingleton(state);
        builder.Services.AddSingleton<EditorPageState>();
        await using var app = builder.Build();
        await app.StartAsync(host);
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.PushModalAsync("/modal");
        await navigation.GoToAsync("/step");
        await navigation.PushModalAsync("/editor");
        await navigation.PopModalAsync();
        await navigation.GoBackAsync();
        host.Comment("Back turned off, and an item in the place of the close button");
        for (state.Step = 1; state.Step < 3; state.Step++)
        {
            await state.RefreshAsync();
        }

        await navigation.PopModalAsync();
        return host;
    }

    private static async Task<GoldenHost> RecordPageTitlesAsync()
    {
        var state = new GoldenState();
        var host = new GoldenHost("The title of a page with a List, changed and gone, of one with a ScrollView, of one that doesn't scroll, and of an opened one.");
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<GoldenTitlePage>().AddRoute<GoldenTitlePage>("/").AddRoute<GoldenTitlePage>("/opened");
        builder.Services.AddSingleton(state);
        await using var app = builder.Build();
        await app.StartAsync(host);
        for (state.Step = 1; state.Step < 6; state.Step++)
        {
            await state.RefreshAsync();
        }

        state.Step = 1;
        await app.Services.GetRequiredService<INavigation>().GoToAsync("/opened");
        state.Step = 3;
        await state.RefreshAsync();
        return host;
    }

    private static async Task<GoldenHost> RecordFlowDirectionAsync()
    {
        var state = new GoldenState();
        var host = new GoldenHost("A theme that is right-to-left, a page in it that isn't, and the other way around.");
        var builder = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<GoldenFlowDirectionPage>()
            .AddRoute<GoldenFlowDirectionPage>("/")
            .AddRoute<GoldenFlowDirectionPage>("/opened")
            .ConfigureTheme(theme => theme.FlowDirection = FlowDirection.RightToLeft);
        builder.Services.AddSingleton(state);
        await using var app = builder.Build();
        await app.StartAsync(host);
        for (state.Step = 1; state.Step < 5; state.Step++)
        {
            await state.RefreshAsync();
        }

        host.Comment("The theme isn't any more");
        app.Services.GetRequiredService<WatchiousTheme>().FlowDirection = FlowDirection.MatchParent;
        host.Comment("Opened");
        await app.Services.GetRequiredService<INavigation>().GoToAsync("/opened");
        return host;
    }

    private static async Task<GoldenHost> RecordDialogsAsync()
    {
        var host = new GoldenHost("Dialogs over a page, one after the other.");
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<DialogPage>().Build();
        await app.StartAsync(host);
        var dialogs = app.Services.GetRequiredService<IDialogService>();
        host.Comment("An alert");
        _ = dialogs.DisplayAlertAsync("Delete this workout?", "It can't be undone.", "Delete", "Cancel", isDestructive: true);
        _ = dialogs.DisplayAlertAsync("Start a run?", null, "Start", "Not now");
        _ = dialogs.DisplayAlertAsync("Phone not reachable", "Try again next to it.", "OK");
        _ = dialogs.DisplayActionSheetAsync("Workout", "Cancel", "Delete", "Rename");
        _ = dialogs.DisplayPromptAsync("Name", "Of the workout", "Save", placeholder: "Run");
        _ = dialogs.DisplayPromptAsync("Name", accept: "Save", maxLength: 20, keyboard: Keyboard.Plain, initialValue: "Morning run");
        foreach (var (comment, button) in new[]
        {
            ("Without a message, for something that deletes nothing", "Delete"),
            ("With one button", "Not now"),
            ("An action sheet", "OK"),
            ("A prompt", "Rename"),
            ("With a text already, and no message", "Save"),
            ("Closed", "Cancel"),
        })
        {
            host.Comment(comment);
            var node = host.Tree.Root.Descendants().Last(node => node.Type == "Button" && node.Content == button);
            await app.DispatchEventAsync(node.Events["click"], "click", null);
        }

        return host;
    }

    private static async Task<GoldenHost> RecordWatchiousTextsAsync()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("sk-SK");
        var host = new GoldenHost("Watchious's own texts in the app's words: over a page that failed, in a prompt, and for the host's own error.");
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FailingPage>().UseWatchiousTexts<Strings>();
        builder.Services.AddSingleton(new FailingPageState { FailsToRender = true });
        await using var app = builder.Build();
        await app.StartAsync(host);
        _ = app.Services.GetRequiredService<IDialogService>().DisplayPromptAsync("Name");
        return host;
    }

    private static async Task<GoldenHost> RecordConfirmationsAsync()
    {
        var host = new GoldenHost("Confirmations over a page, one after the other. The host closes them by itself.");
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<DialogPage>().Build();
        await app.StartAsync(host);
        var dialogs = app.Services.GetRequiredService<IDialogService>();
        host.Comment("Something worked");
        _ = dialogs.DisplayConfirmationAsync(ConfirmationKind.Success, "Saved");
        _ = dialogs.DisplayConfirmationAsync(ConfirmationKind.Failure, "Couldn't connect", TimeSpan.FromSeconds(10));
        _ = dialogs.DisplayConfirmationAsync(ConfirmationKind.OpenOnPhone, "Continue on phone");
        _ = dialogs.DisplayConfirmationAsync(ConfirmationKind.Failure, "Your workout couldn't be sent to the phone");
        foreach (var comment in new[]
        {
            "Something failed, with a duration",
            "The phone goes on",
            "With a text that doesn't fit in one line",
            "Closed",
        })
        {
            host.Comment(comment);
            var node = host.Tree.Root.Descendants().Single(node => node.Type == "Dialog");
            await app.DispatchEventAsync(node.Events["dismissed"], "dismissed", null);
        }

        return host;
    }

    private static async Task<GoldenHost> RecordNotificationViewsAsync()
    {
        var host = new GoldenHost("Notifications that the app draws itself, beside its pages. The app's own screen never shows them.");
        await using var app = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<DialogPage>()
            .ConfigureNotifications(notifications => notifications.AddCategory("set").AddCategory("quiet"))
            .AddNotificationView<GoldenNotificationView>("set", isInteractive: true)
            .AddNotificationView<GoldenNotificationView>("quiet")
            .Build();
        await app.StartAsync(host);
        var views = app.Services.GetRequiredService<NotificationViews>();
        host.Comment("One with a button that works");
        views.Show(1, new NotificationContent(10, "Next set", "set") { Data = new Dictionary<string, string> { ["set"] = "3" } });
        host.Comment("Its button was tapped");
        var button = host.Tree.Root.Descendants().Single(node => node.Type == "Button" && node.Content == "Set 3");
        await app.DispatchEventAsync(button.Events["click"], "click", null);
        host.Comment("One whose view fails shows its texts");
        views.Show(2, new NotificationContent(0, "Well done", "quiet") { Subtitle = "This week", Body = "Three workouts" });
        host.Comment("The first one is gone");
        views.Remove(1);
        return host;
    }

    private static async Task<GoldenHost> RecordBackgroundAsync()
    {
        var host = new GoldenHost("A page's Background: a color, a gradient and none.");
        await using var app = CreateApp<ColoredPage>(new GoldenState());
        await app.StartAsync(host);
        foreach (var button in new[] { "Gradient", "Theme" })
        {
            var node = host.Tree.Root.Descendants().Single(node => node.Type == "Button" && node.Content == button);
            await app.DispatchEventAsync(node.Events["click"], "click", null);
        }

        return host;
    }

    private static async Task<GoldenHost> RecordWithFontsAsync<TPage>(string comment, int steps)
        where TPage : IComponent
    {
        var state = new GoldenState();
        var host = new GoldenHost(comment);
        var builder = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<TPage>()
            .ConfigureFonts(fonts => fonts.AddFont("BebasNeue-Regular.ttf", "Bebas"));
        builder.Services.AddSingleton(state);
        await using var app = builder.Build();
        await app.StartAsync(host);
        for (state.Step = 1; state.Step < steps; state.Step++)
        {
            await state.RefreshAsync();
        }

        return host;
    }

    private static async Task<GoldenHost> RecordThemeAsync()
    {
        var state = new GoldenState();
        var theme = new GoldenTheme();
        var host = new GoldenHost("The app's theme, whose colors the controls have by themselves and through ThemeColors.");
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<GoldenThemePage>();
        builder.Services.AddSingleton(state).AddSingleton<ITheme>(theme);
        await using var app = builder.Build();
        host.Comment("No colors: the platform's own");
        await app.StartAsync(host);
        for (; state.Step < 2; state.Step++)
        {
            if (state.Step == 1)
            {
                host.Comment("In a List");
                await state.RefreshAsync();
            }

            host.Comment("All colors, dark ones");
            theme.Change(Colors.OrangeRed, Colors.Yellow, Colors.MidnightBlue, Colors.Purple, useDynamicColor: true);
            host.Comment("Light ones, whose text color follows from them");
            theme.Change(Colors.Gold, surface: Colors.LightBlue, error: Colors.Pink);
            host.Comment("None again");
            theme.Change();
        }

        return host;
    }

    private static async Task<GoldenHost> RecordFailedBatchAsync()
    {
        var state = new GoldenState { Items = ["a", "b!", "c"] };
        var host = new GoldenHost("A batch fails, so the renderer sends the whole tree again, and goes on from there.");
        await using var app = CreateApp<GoldenListPage>(state);
        await app.StartAsync(host);
        host.IsNextBatchCut = true;
        state.Items = ["c", "b!", "a", "d"];
        await state.RefreshAsync();
        state.Items = ["d", "c", "b!", "a"];
        await state.RefreshAsync();
        return host;
    }

    // What the renderer never sends, each after a tree that was in order.
    private static GoldenHost RecordRefusedBatches()
    {
        var host = new GoldenHost("Batches that a host must refuse instead of showing something wrong.");
        (string Reason, Action<PatchWriter> Write)[] batches =
        [
            ("A node that was never created", writer => writer.SetText(99, "?")),
            ("A node that was removed with its parent", writer =>
            {
                writer.RemoveChild(0, 0);
                writer.SetText(3, "?");
            }),
            ("A node created twice", writer => writer.CreateElement(2, "Label")),
            ("A child inserted behind the end", writer =>
            {
                writer.CreateElement(9, "Label");
                writer.InsertChild(1, 3, 9);
            }),
            ("A child inserted before the start", writer =>
            {
                writer.CreateElement(9, "Label");
                writer.InsertChild(1, -1, 9);
            }),
            ("A child removed that isn't there", writer => writer.RemoveChild(1, 2)),
            ("A child moved that isn't there", writer => writer.MoveChild(1, 2, 0)),
            ("A child moved behind the end", writer => writer.MoveChild(1, 0, 2)),
        ];
        foreach (var (reason, write) in batches)
        {
            host.Comment("In order");
            host.Add(Write(WriteTree));
            host.AddRefused(reason, Write(write));
        }

        host.AddRefused("Nothing but the version, after a batch that failed", Write(_ => { }));
        host.Comment("In order");
        host.Add(Write(WriteTree));
        var unknownOperation = Write(writer => writer.Reset());
        unknownOperation[4] = 99;
        host.AddRefused("An operation of a newer protocol", unknownOperation);
        var newerVersion = Write(WriteTree);
        newerVersion[0]++;
        host.AddRefused("A newer version of the protocol", newerVersion);
        host.Comment("In order again");
        host.Add(Write(WriteTree));
        return host;
    }

    private static void WriteTree(PatchWriter writer)
    {
        writer.Reset();
        writer.CreateElement(1, "VStack");
        writer.CreateElement(2, "Label");
        writer.CreateText(3, "First");
        writer.InsertChild(2, 0, 3);
        writer.InsertChild(1, 0, 2);
        writer.CreateElement(4, "Button");
        writer.SetAttribute(4, "Text", "Second");
        writer.SetEvent(4, "click", 5);
        writer.InsertChild(1, 1, 4);
        writer.InsertChild(0, 0, 1);
    }

    private static byte[] Write(Action<PatchWriter> write)
    {
        var writer = new PatchWriter();
        writer.Begin();
        write(writer);
        return writer.WrittenSpan.ToArray();
    }

    private static WatchiousApp CreateApp<TPage>(GoldenState state)
        where TPage : IComponent
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<TPage>();
        builder.Services.AddSingleton(state);
        return builder.Build();
    }
}
