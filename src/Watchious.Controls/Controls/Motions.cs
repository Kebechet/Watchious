namespace Watchious.Controls;

internal enum MotionKind
{
    Opacity,
    Scale,
    Rotation,
    Translation,
}

// What FadeToAsync, ScaleToAsync, RotateToAsync and TranslateToAsync have made of a control. The watch draws the way there. The end
// comes from a timer here and not from the watch, which doesn't draw a control that is scrolled away or behind another page.
internal sealed class Motions
{
    // Of every control that isn't on the page any more.
    public static readonly Motions Gone = new();

    private readonly Motion?[] _motions = new Motion?[Enum.GetValues<MotionKind>().Length];

    // Only a translation has another Y than 0.
    public Task<bool> StartAsync(MotionKind kind, (double X, double Y) parameter, (double X, double Y) target, Animation animation)
    {
        if (this == Gone)
        {
            return Task.FromCanceled<bool>(new CancellationToken(canceled: true));
        }

        _motions[(int)kind]?.End(isCanceled: true);
        var motion = new Motion(parameter, target, animation);
        _motions[(int)kind] = motion;
        return motion.Completion;
    }

    // The motion's, until the page gives the parameter another value.
    public (double X, double Y) Value(MotionKind kind, (double X, double Y) parameter)
    {
        var motion = _motions[(int)kind];
        if (motion is null)
        {
            return parameter;
        }

        if (motion.Parameter != parameter)
        {
            motion.End(isCanceled: true);
            _motions[(int)kind] = null;
            return parameter;
        }

        return motion.Target;
    }

    public void OnShown()
    {
        foreach (var motion in _motions)
        {
            motion?.OnShown();
        }
    }

    // The control is gone, and what waits for a motion of it ends there, as it would work on a page that nobody sees.
    public void Leave()
    {
        foreach (var motion in _motions)
        {
            motion?.Leave();
        }
    }

    // "Scale Linear 0.25, Rotation Spring 0.5 0": how the ones that are on their way get there.
    public string? ToProtocol()
    {
        var moving = _motions
            .Select((motion, kind) => (Motion: motion, Kind: (MotionKind)kind))
            .Where(entry => entry.Motion?.Completion.IsCompleted is false)
            .Select(entry => $"{entry.Kind} {entry.Motion!.Animation.ToProtocol()}");
        return ProtocolValue.UnlessEmpty(string.Join(", ", moving));
    }

    // The watch starts a frame after the batch is on its screen, and the next motion would cut off the last step.
    private static readonly TimeSpan TwoFrames = TimeSpan.FromMilliseconds(34);

    private sealed class Motion((double X, double Y) parameter, (double X, double Y) target, Animation animation)
    {
        private readonly TaskCompletionSource<bool> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource _ended = new();
        private bool _isShown;

        public (double X, double Y) Parameter { get; } = parameter;

        public (double X, double Y) Target { get; } = target;

        public Animation Animation { get; } = animation;

        public Task<bool> Completion => _completion.Task;

        public void OnShown()
        {
            if (!_isShown)
            {
                _isShown = true;
                _ = EndInTimeAsync();
            }
        }

        public void End(bool isCanceled)
        {
            _completion.TrySetResult(isCanceled);
            _ended.Cancel();
        }

        public void Leave()
        {
            _completion.TrySetCanceled();
            _ended.Cancel();
        }

        private async Task EndInTimeAsync()
        {
            await Task.Delay(Animation.Duration + TwoFrames, _ended.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            _completion.TrySetResult(false);
        }
    }
}
