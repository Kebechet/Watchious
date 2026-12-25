using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

// https://github.com/Kebechet/Watchious/issues/55
public class DialogTests
{
    [Theory]
    [InlineData("Delete", "Deleted")]
    [InlineData("Cancel", "Kept")]
    public async Task Alert_OfAPage_GetsItsAnswer(string button, string expected)
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var asking = ClickAsync(app, host, "Ask");
        var dialog = Dialog(host).ShouldNotBeNull();

        // Act
        await ClickAsync(app, host, button);
        await asking;

        // Assert
        dialog.Attribute("Style").ShouldBe("Alert");
        dialog.Attribute("Title").ShouldBe("Delete this workout?");
        dialog.Attribute("Message").ShouldBe("It can't be undone.");
        dialog.VisibleChildren.Select(child => (child.Content, child.Attribute("Role"))).ShouldBe([("Delete", "Destructive"), ("Cancel", "Cancel")]);
        Dialog(host).ShouldBeNull();
        host.LastTree.Descendants().ShouldContain(node => node.Content == expected);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task TapOnThePageBehindADialog_IsDropped()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var asking = ClickAsync(app, host, "Ask");

        // Act
        await ClickAsync(app, host, "Count");
        await ClickAsync(app, host, "Cancel");
        await asking;
        var countAfterTheDialog = CountLabel(host);
        await ClickAsync(app, host, "Count");

        // Assert
        countAfterTheDialog.ShouldBe("Count: 0");
        Dialog(host).ShouldBeNull();
        CountLabel(host).ShouldBe("Count: 1");
    }

    [Fact]
    public async Task DialogClosedOnTheWatch_IsAnsweredByCancel()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<IDialogService>();
        var alert = dialogs.DisplayAlertAsync("Discard changes?", null, "Discard", "Keep");
        var sheet = dialogs.DisplayActionSheetAsync("Sort by", "Cancel", null, "Name", "Date");
        var sheetWithoutCancel = dialogs.DisplayActionSheetAsync("Sort by", null, null, "Name", "Date");
        var prompt = dialogs.DisplayPromptAsync("Name");
        var message = dialogs.DisplayAlertAsync("Phone not reachable", null, "OK");

        // Act
        for (var index = 0; index < 5; index++)
        {
            await DismissAsync(app, host);
        }

        // Assert
        (await alert).ShouldBeFalse();
        (await sheet).ShouldBe("Cancel");
        (await sheetWithoutCancel).ShouldBeNull();
        (await prompt).ShouldBeNull();
        await message;
        Dialog(host).ShouldBeNull();
    }

    [Fact]
    public async Task ActionSheet_ReturnsTheChosenButton()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<IDialogService>();
        var choice = dialogs.DisplayActionSheetAsync("Workout", "Cancel", "Delete", "Rename", "Share");
        var buttons = Dialog(host)!.VisibleChildren.Select(child => (child.Content, child.Attributes.GetValueOrDefault("Role"))).ToList();

        // Act
        await ClickAsync(app, host, "Share");

        // Assert
        (await choice).ShouldBe("Share");
        buttons.ShouldBe([("Rename", null), ("Share", null), ("Delete", "Destructive"), ("Cancel", "Cancel")]);
    }

    [Theory]
    [InlineData("Save", "Evening run")]
    [InlineData("Cancel", null)]
    public async Task Prompt_ReturnsTheTypedText(string button, string? expected)
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<IDialogService>();
        var answer = dialogs.DisplayPromptAsync("Name", "Of the workout", "Save", placeholder: "Run", initialValue: "Morning run");
        var field = Dialog(host)!.Single("TextField");
        var initialText = field.Attribute("Text");

        // Act
        await app.DispatchEventAsync(field.Events["changed"], "changed", "Evening run");
        await ClickAsync(app, host, button);

        // Assert
        initialText.ShouldBe("Morning run");
        field.Attribute("Placeholder").ShouldBe("Run");
        (await answer).ShouldBe(expected);
    }

    [Fact]
    public async Task Prompt_HasTheKeyboardForItsAnswer()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<IDialogService>();

        // Act
        var answer = dialogs.DisplayPromptAsync("Distance", maxLength: 5, keyboard: Keyboard.Numeric);

        // Assert
        var field = Dialog(host)!.Single("TextField");
        field.Attribute("Keyboard").ShouldBe("Numeric");
        field.Attribute("MaxLength").ShouldBe("5");
        await DismissAsync(app, host);
        (await answer).ShouldBeNull();
    }

    [Fact]
    public async Task Dialogs_ShowOneAfterTheOther()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<DialogService>();
        var first = dialogs.DisplayAlertAsync("First", null, "Yes", "No");
        var second = dialogs.DisplayAlertAsync("Second", null, "Yes", "No");
        var titleBefore = Dialog(host)!.Attribute("Title");
        var request = dialogs.Current.ShouldNotBeNull();

        // Act
        await ClickAsync(app, host, "Yes");
        // A second tap that was on its way when the dialog closed.
        dialogs.Answer(request, request.Buttons[1]);

        // Assert
        titleBefore.ShouldBe("First");
        Dialog(host)!.Attribute("Title").ShouldBe("Second");
        (await first).ShouldBeTrue();
        second.IsCompleted.ShouldBeFalse();
    }

    [Fact]
    public async Task OpenDialog_ShowsAgainOnTheNextHost()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var answer = app.Services.GetRequiredService<IDialogService>().DisplayAlertAsync("Stay?", null, "Yes", "No");
        var nextHost = new RecordingHost();
        await app.DetachAsync(host);

        // Act
        await app.StartAsync(nextHost);
        await ClickAsync(app, nextHost, "Yes");

        // Assert
        (await answer).ShouldBeTrue();
    }

    [Fact]
    public async Task DialogOfABackgroundThread_Shows()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<IDialogService>();

        // Act
        var answer = Task.Run(() => dialogs.DisplayAlertAsync("From a service", null, "OK"), TestContext.Current.CancellationToken);
        await WaitForDialogAsync(host);
        await ClickAsync(app, host, "OK");

        // Assert
        await answer.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DisposedApp_LeavesNoSubscriber()
    {
        // Arrange
        var (app, _) = await StartAsync();
        var dialogs = app.Services.GetRequiredService<DialogService>();
        var hadSubscribers = dialogs.HasChangedSubscribers;

        // Act
        await app.DisposeAsync();

        // Assert
        hadSubscribers.ShouldBeTrue();
        dialogs.HasChangedSubscribers.ShouldBeFalse();
    }

    [Fact]
    public async Task DialogWithoutATitleOrAButton_IsRefused()
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<IDialogService>();

        // Act
        var withoutTitle = () => dialogs.DisplayAlertAsync("", "Message", "OK");
        var withoutButtonText = () => dialogs.DisplayAlertAsync("Title", null, "Delete", "");
        var withoutButtons = () => dialogs.DisplayActionSheetAsync("Title", null, null);

        // Assert
        await withoutTitle.ShouldThrowAsync<ArgumentException>();
        await withoutButtonText.ShouldThrowAsync<ArgumentException>();
        await withoutButtons.ShouldThrowAsync<ArgumentException>();
    }

    // https://github.com/Kebechet/Watchious/issues/112
    [Fact]
    public async Task Confirmation_CompletesWhenTheWatchClosedIt()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<IDialogService>();
        var confirmation = dialogs.DisplayConfirmationAsync(ConfirmationKind.Failure, "Couldn't connect", TimeSpan.FromSeconds(1.5));
        var dialog = Dialog(host).ShouldNotBeNull();
        var isCompletedWhileItShows = confirmation.IsCompleted;

        // Act
        await ClickAsync(app, host, "Count");
        await DismissAsync(app, host);

        // Assert
        await confirmation.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        isCompletedWhileItShows.ShouldBeFalse();
        dialog.Attribute("Style").ShouldBe("Confirmation");
        dialog.Attribute("Kind").ShouldBe("Failure");
        dialog.Attribute("Title").ShouldBe("Couldn't connect");
        dialog.Attribute("Duration").ShouldBe("1500");
        dialog.VisibleChildren.ShouldBeEmpty();
        Dialog(host).ShouldBeNull();
        CountLabel(host).ShouldBe("Count: 0");
    }

    [Fact]
    public async Task ConfirmationWithoutADuration_LeavesItToTheWatch()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        _ = app.Services.GetRequiredService<IDialogService>().DisplayConfirmationAsync(ConfirmationKind.Success, "Saved");

        // Assert
        Dialog(host)!.Attributes.Keys.ShouldNotContain("Duration");
    }

    [Fact]
    public async Task ConfirmationWithoutATextOrTime_IsRefused()
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;
        var dialogs = app.Services.GetRequiredService<IDialogService>();

        // Act
        var withoutText = () => dialogs.DisplayConfirmationAsync(ConfirmationKind.Success, "");
        var withoutTime = () => dialogs.DisplayConfirmationAsync(ConfirmationKind.Success, "Saved", TimeSpan.Zero);

        // Assert
        await withoutText.ShouldThrowAsync<ArgumentException>();
        await withoutTime.ShouldThrowAsync<ArgumentOutOfRangeException>();
    }

    private static async Task<(WatchiousApp App, RecordingHost Host)> StartAsync()
    {
        var host = new RecordingHost();
        var app = WatchiousApp.CreateBuilder().UseWatchiousApp<DialogPage>().Build();
        await app.StartAsync(host);
        return (app, host);
    }

    private static UiNode? Dialog(RecordingHost host)
    {
        return host.Read(tree => tree.Descendants().SingleOrDefault(node => node.Type == "Dialog"));
    }

    private static string? CountLabel(RecordingHost host)
    {
        return host.LastTree.Descendants().Last(node => node.Type == "Label").Content;
    }

    private static Task ClickAsync(WatchiousApp app, RecordingHost host, string button)
    {
        return app.DispatchEventAsync(host.Button(button).Events["click"], "click", null);
    }

    private static Task DismissAsync(WatchiousApp app, RecordingHost host)
    {
        return app.DispatchEventAsync(Dialog(host)!.Events["dismissed"], "dismissed", null);
    }

    private static async Task WaitForDialogAsync(RecordingHost host)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Dialog(host) is null)
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline, "The dialog didn't show.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }
}
