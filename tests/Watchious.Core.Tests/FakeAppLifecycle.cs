using Watchious.Essentials;

namespace Watchious.Core.Tests;

internal sealed class FakeAppLifecycle : IAppLifecycle
{
    public AppState State { get; private set; } = AppState.Active;

    public bool HasSubscribers => StateChanged is not null;

    public event EventHandler<AppStateChangedEventArgs>? StateChanged;

    public void ChangeTo(AppState state)
    {
        State = state;
        StateChanged?.Invoke(this, new AppStateChangedEventArgs(state));
    }
}
