using Watchious.Hosting;

namespace Minimal;

public static class MinimalProgram
{
#if MANY
    public const int Buttons = 200;
#else
    public const int Buttons = 1;
#endif

    public static WatchiousApp CreateWatchiousApp()
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.UseWatchiousApp<StartPage>();
        return builder.Build();
    }
}
