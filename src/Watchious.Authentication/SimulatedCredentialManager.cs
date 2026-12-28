using Watchious.Essentials;

namespace Watchious.Authentication;

// The Credential Manager of the preview, live mode and an app's tests: it has what the app gave AddCredentialManager, and asks in a dialog.
internal sealed class SimulatedCredentialManager(ISimulatedWatch watch, IReadOnlyList<SavedCredential> saved) : ICredentialManager
{
    public bool IsSupported => true;

    public async Task<CredentialAnswer> GetCredentialAsync(GetCredentialOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.ThrowIfEmpty();
        var fitting = saved.FirstOrDefault(credential => credential.IsWantedBy(options));
        if (fitting is null)
        {
            return new CredentialAnswer(CredentialStatus.NothingSaved);
        }

        var isAllowed = await watch.ConfirmAsync("Sign in?", fitting.Description, "Sign in", "Cancel").WaitAsync(cancellationToken);
        return isAllowed ? new CredentialAnswer(CredentialStatus.Chosen, fitting) : new CredentialAnswer(CredentialStatus.Cancelled);
    }

    public Task ClearCredentialStateAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
