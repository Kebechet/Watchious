using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;

namespace Watchious.Navigation;

// The open dialog, after the pages in the NavigationStack element, so that it covers them (WatchiousRenderer.CoveringElementTypes).
// Its buttons and text field are elements in it; each host knows a dialog's Style and its buttons' Role and picks the platform's own.
internal sealed class DialogView : ComponentBase, IDisposable
{
    [Inject]
    private DialogService Dialogs { get; set; } = default!;

    public void Dispose()
    {
        Dialogs.Changed -= OnDialogsChanged;
    }

    protected override void OnInitialized()
    {
        Dialogs.Changed += OnDialogsChanged;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var dialog = Dialogs.Current;
        if (dialog is null)
        {
            return;
        }

        builder.OpenElement(0, "Dialog");
        builder.SetKey(dialog);
        builder.AddAttribute(1, "Style", dialog.Style.ToString());
        builder.AddAttribute(2, "Title", dialog.Title);
        builder.AddAttribute(3, "Message", dialog.Message);
        builder.AddAttribute(4, "ondismissed", EventCallback.Factory.Create<NativeEventArgs>(this, () => Dialogs.Answer(dialog, null)));
        if (dialog.HasTextField)
        {
            builder.OpenComponent<TextField>(5);
            builder.AddComponentParameter(6, nameof(TextField.Placeholder), dialog.Placeholder);
            builder.AddComponentParameter(7, nameof(TextField.Text), dialog.Text);
            builder.AddComponentParameter(8, nameof(TextField.TextChanged), EventCallback.Factory.Create<string>(this, text => dialog.Text = text));
            builder.CloseComponent();
        }

        foreach (var button in dialog.Buttons)
        {
            builder.OpenElement(9, "Button");
            builder.AddAttribute(10, "Text", button.Text);
            builder.AddAttribute(11, "Role", button.Role == DialogButtonRole.None ? null : button.Role.ToString());
            builder.AddAttribute(12, "onclick", EventCallback.Factory.Create<NativeEventArgs>(this, () => Dialogs.Answer(dialog, button)));
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private void OnDialogsChanged()
    {
        _ = InvokeAsync(StateHasChanged);
    }
}
