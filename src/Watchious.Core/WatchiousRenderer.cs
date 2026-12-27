using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.Logging;
using Watchious.Protocol;

namespace Watchious;

/// <summary>Sends the native host only what changed: each render batch becomes one buffer of patches (protocol v3).</summary>
public sealed class WatchiousRenderer : Renderer
{
    private readonly IWatchiousHost _host;
    private readonly ILogger _logger;
    private readonly NativeTree _tree = new();
    private readonly PatchWriter _patches = new();
    // The batches sent so far, and which of them drew the whole tree again last (0: none has).
    private long _batchCount;
    private long _redrawBatch;
    private Task _redraw = Task.CompletedTask;
    private volatile bool _hasRedrawFailed;

    /// <summary>Creates the renderer of one app on one host.</summary>
    /// <param name="services">The app's services.</param>
    /// <param name="loggerFactory">The app's logging.</param>
    /// <param name="host">Where the app shows.</param>
    public WatchiousRenderer(IServiceProvider services, ILoggerFactory loggerFactory, IWatchiousHost host)
        : base(services, loggerFactory)
    {
        _host = host;
        _logger = loggerFactory.CreateLogger<WatchiousRenderer>();
        UnhandledSynchronizationException += OnUnhandledSynchronizationException;
    }

    /// <inheritdoc />
    public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

    /// <summary>
    /// The types of elements that cover their earlier siblings of these types, as pages in a navigation stack and the dialog
    /// over them ("Page" and "Dialog" in Watchious.Controls).
    /// </summary>
    /// <remarks>
    /// An event from a covered one is dropped: the user tapped it before the element that covers it reached the screen, such as
    /// the second tap of a double tap on a button that opens a page.
    /// </remarks>
    public IReadOnlyCollection<string> CoveringElementTypes { get; init; } = [];

    /// <summary>
    /// The names of the events that the host sends by itself, as an answer to what the app wanted from it ("scrolledto" in
    /// Watchious.Controls). They also come through from a covered element.
    /// </summary>
    public IReadOnlyCollection<string> AnswerEventNames { get; init; } = [];

    /// <summary>
    /// The types of elements that join the text in them ("Label" in Watchious.Controls), so that the space in "@Count @Unit"
    /// counts.
    /// </summary>
    /// <remarks>
    /// Elsewhere blank text, such as the line breaks between two controls in the Razor markup, isn't sent to the host.
    /// </remarks>
    public IReadOnlyCollection<string> TextElementTypes
    {
        get => _tree.TextElementTypes;
        init => _tree.TextElementTypes = value;
    }

    /// <summary>
    /// Runs around each event handler, on the dispatcher, until the handler has ended. By default nothing but the handler runs.
    /// </summary>
    public Func<Func<Task>, Task> RunEventHandlerAsync { get; init; } = handler => handler();

    /// <inheritdoc />
    protected override RendererInfo RendererInfo { get; } = new("Watchious", isInteractive: true);

    /// <summary>Renders a component as the root of the app.</summary>
    /// <param name="componentType">The component.</param>
    /// <returns>A task that ends once the component and those in it are initialized.</returns>
    public Task AddRootComponentAsync(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type componentType)
    {
        return Dispatcher.InvokeAsync(() =>
        {
            var component = InstantiateComponent(componentType);
            var componentId = AssignRootComponentId(component);
            _tree.AddRootComponent(componentId);
            return RenderRootComponentAsync(componentId);
        });
    }

    /// <summary>The user did something with a control, or a native view raised an event.</summary>
    /// <param name="eventHandlerId">The number that the host got with the event.</param>
    /// <param name="eventName">The event's name, such as "click".</param>
    /// <param name="value">What the control sends with it, such as the new text of a TextField.</param>
    /// <returns>A task that ends with the event handler.</returns>
    public Task DispatchNativeEventAsync(ulong eventHandlerId, string eventName, string? value)
    {
        return Dispatcher.InvokeAsync(() =>
        {
            if (!AnswerEventNames.Contains(eventName) && _tree.IsCovered(eventHandlerId, CoveringElementTypes))
            {
                _logger.LogDebug("Dropped the {EventName} event of a covered element (handler {EventHandlerId}).", eventName, eventHandlerId);
                return Task.CompletedTask;
            }

            return RunEventHandlerAsync(() => DispatchEventAsync(eventHandlerId, null, new NativeEventArgs(eventName, value)));
        });
    }

    /// <inheritdoc />
    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch)
    {
        _patches.Begin();
        if (_batchCount == 0)
        {
            // The host may still have the tree of an earlier renderer.
            _patches.Reset();
        }

        _tree.Apply(renderBatch, _patches);
        var shown = _patches.HasOperations ? ShowAsync() : Task.CompletedTask;
        var disposed = renderBatch.DisposedEventHandlerIDs;
        if (disposed.Count > 0)
        {
            // Copied: Blazor reuses the batch's buffers once this returns.
            _ = ForgetEventHandlersWhenShownAsync(shown, disposed.Array.AsSpan(0, disposed.Count).ToArray());
        }

        return shown;
    }

    // Sends _patches and completes once the host shows them, or shows the whole tree instead after a failure.
    private async Task ShowAsync()
    {
        var batch = ++_batchCount;
        try
        {
            await _host.ApplyPatches(_patches.WrittenSpan).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            await Dispatcher.InvokeAsync(() => RedrawAfterFailureAsync(batch, exception));
        }
    }

    // The batches already on their way behind a failed one fail with it. One redraw, sent after all of them, has their
    // changes too, so only a batch sent after the last redraw needs another. No second try for a redraw that fails.
    private async Task RedrawAfterFailureAsync(long failedBatch, Exception exception)
    {
        while (failedBatch > _redrawBatch && !_redraw.IsCompleted)
        {
            await _redraw;
        }

        if (failedBatch > _redrawBatch && !_hasRedrawFailed)
        {
            _logger.LogError(exception, "The host couldn't apply a batch of patches, so it gets the whole screen again.");
            _patches.Begin();
            _tree.WriteAll(_patches);
            _redrawBatch = ++_batchCount;
            _redraw = ShowRedrawAsync();
        }

        await _redraw;
    }

    private async Task ShowRedrawAsync()
    {
        try
        {
            await _host.ApplyPatches(_patches.WrittenSpan).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _hasRedrawFailed = true;
            _host.ReportError(new InvalidOperationException("The host couldn't draw the screen again after a failed batch of patches.", exception));
        }
    }

    // When Blazor itself lets go of them: once the host shows the batch that disposed them.
    private async Task ForgetEventHandlersWhenShownAsync(Task shown, ulong[] eventHandlerIds)
    {
        await shown.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await Dispatcher.InvokeAsync(() => _tree.ForgetEventHandlers(eventHandlerIds));
    }

    /// <inheritdoc />
    protected override void HandleException(Exception exception)
    {
        _host.ReportError(exception);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UnhandledSynchronizationException -= OnUnhandledSynchronizationException;
        }

        base.Dispose(disposing);
    }

    // Of an async void method: it has no task that could carry the exception to whoever called it.
    private void OnUnhandledSynchronizationException(object sender, UnhandledExceptionEventArgs args)
    {
        HandleException((Exception)args.ExceptionObject);
    }
}
