using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Watchious.Doctor;

/// <summary>
/// Windows gives a child process every handle that can be inherited, not only its own three. adb starts a server that
/// goes on running, and with the doctor's output in its hands, whoever reads that output (MSBuild, a pipe) waits for an
/// end that doesn't come.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class StandardHandles
{
    private const uint HANDLE_FLAG_INHERIT = 1;
    private static readonly int[] _inputOutputAndError = [-10, -11, -12];

    public static void KeepFromChildProcesses()
    {
        foreach (var handle in _inputOutputAndError)
        {
            SetHandleInformation(GetStdHandle(handle), HANDLE_FLAG_INHERIT, 0);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int handle);

    [DllImport("kernel32.dll")]
    private static extern bool SetHandleInformation(nint handle, uint mask, uint flags);
}
