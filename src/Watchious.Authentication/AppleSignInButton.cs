using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;
using Button = Watchious.Controls.Button;

namespace Watchious.Authentication;

/// <summary>Apple's own button for Sign in with Apple. On Wear OS there is nothing in its place.</summary>
/// <remarks>
/// <code>
/// &lt;AppleSignInButton OnClick="SignInAsync" /&gt;
/// </code>
/// It only tells of the tap, and IAppleSignInAuthenticator.AuthenticateAsync does the rest. Apple wants its own button on an Apple Watch:
/// https://developer.apple.com/design/human-interface-guidelines/sign-in-with-apple#Displaying-buttons. The preview shows an ordinary one
/// with the text "Sign in with Apple".
/// </remarks>
public sealed class AppleSignInButton : ComponentBase
{
    [Inject]
    internal IAppleSignInAuthenticator Authenticator { get; set; } = null!;

    /// <summary>Runs when the user taps the button.</summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    /// <summary>The colors, of the two that Apple has. They stay as they were at first.</summary>
    [Parameter]
    public AppleSignInButtonStyle Style { get; set; }

    /// <summary>What VoiceOver says for the button. Give it in the user's language, as Apple's picture on the button has its own words.</summary>
    [Parameter]
    public string Description { get; set; } = "Sign in with Apple";

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (!Authenticator.IsSupported)
        {
            return;
        }

        if (OperatingSystem.IsIOS())
        {
            builder.OpenComponent<AppleButton>(0);
            builder.AddComponentParameter(1, nameof(AppleButton.OnClick), OnClick);
            builder.AddComponentParameter(2, nameof(AppleButton.Style), Style);
            builder.AddComponentParameter(3, nameof(AppleButton.Description), Description);
            builder.CloseComponent();
            return;
        }

        builder.OpenComponent<Button>(4);
        builder.AddComponentParameter(5, nameof(Button.Text), "Sign in with Apple");
        builder.AddComponentParameter(6, nameof(Button.OnClick), OnClick);
        builder.AddComponentParameter(7, nameof(Button.Description), Description);
        builder.CloseComponent();
    }

    // Authentication.swift draws it.
    internal sealed class AppleButton : NativeView
    {
        [Parameter]
        public EventCallback OnClick { get; set; }

        [Parameter]
        public AppleSignInButtonStyle Style { get; set; }

        protected override string ViewName => "Watchious.AppleSignInButton";

        protected override void AddNativeAttributes(NativeViewAttributes attributes)
        {
            attributes.Add("Style", Style.ToString());
            attributes.AddEvent("clicked", _ => OnClick.InvokeAsync());
        }
    }
}

/// <summary>The colors of Apple's button.</summary>
public enum AppleSignInButtonStyle
{
    /// <summary>White on dark gray.</summary>
    Black,

    /// <summary>Black on white.</summary>
    White,
}
