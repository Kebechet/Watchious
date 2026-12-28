using Watchious.Essentials;
using Watchious.Glance;

namespace Watchious.Samples.Counter;

// The taps on the first page's button. Siri adds one too (AddTap.cs). The page, the watch face and the card show them.
public sealed class Taps(IPreferences preferences, IComplications complications, IGlanceCards cards)
{
    public const int Goal = 20;
    private const string CountKey = "taps";
    private readonly Lock _lock = new();

    // On any thread.
    public event EventHandler? Changed;

    public int Count => preferences.Get(CountKey, 0);

    public async Task<int> AddAsync()
    {
        int count;
        lock (_lock)
        {
            count = Count + 1;
            preferences.Set(CountKey, count);
        }

        CounterWidget.Show(count);
        Changed?.Invoke(this, EventArgs.Empty);
        await complications.UpdateAsync(TapsComplication.Id);
        await cards.UpdateAsync(TodayCard.Id);
        return count;
    }
}
