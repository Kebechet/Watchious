namespace Watchious.Garmin;

/// <summary>A Garmin watch that the user hasn't accepted yet asks for the app.</summary>
public sealed class GarminPairingRequestedEventArgs : EventArgs
{
    private readonly Action _accept;

    internal GarminPairingRequestedEventArgs(string code, Action accept)
    {
        Code = code;
        _accept = accept;
    }

    /// <summary>
    /// Six digits, which the watch shows too. Show them to the user, who accepts the watch only when both are the same: any other
    /// app on the phone can ask as well.
    /// </summary>
    public string Code { get; }

    /// <summary>The user has compared the codes and accepts the watch, for good.</summary>
    public void Accept()
    {
        _accept();
    }
}
