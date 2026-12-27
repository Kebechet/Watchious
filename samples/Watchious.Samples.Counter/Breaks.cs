using Watchious.Essentials;
using Watchious.Glance;

namespace Watchious.Samples.Counter;

// Whoever starts a break, the complication and the card show it: the user on the Break page, the phone or a server (BreakFromAfar.cs).
public sealed class Breaks(IPreferences preferences, IComplications complications, IGlanceCards cards)
{
    private const string EndKey = "break-end";

    // On any thread.
    public event EventHandler? Changed;

    // Null without a break. It may be over.
    public DateTimeOffset? End
    {
        get
        {
            var end = preferences.Get(EndKey, 0L);
            return end == 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(end);
        }
    }

    public async Task SetEndAsync(DateTimeOffset? end)
    {
        preferences.Set(EndKey, end?.ToUnixTimeMilliseconds() ?? 0);
        Changed?.Invoke(this, EventArgs.Empty);
        await complications.UpdateAsync(BreakComplication.Id);
        await cards.UpdateAsync(TodayCard.Id);
    }
}
