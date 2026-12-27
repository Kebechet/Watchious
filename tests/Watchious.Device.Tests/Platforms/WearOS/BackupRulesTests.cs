using System.Xml;
using Android.App;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.DeviceTests;

// The rules name files by paths that nothing else ties to the ones Watchious writes, and Android ignores a path that doesn't exist.
public sealed class BackupRulesTests(ISecureStorage storage, IHealthService health) : IAsyncDisposable
{
    private readonly List<string> _excluded = ReadExcluded("watchious_data_extraction_rules");

    public async ValueTask DisposeAsync()
    {
        storage.RemoveAll();
        await health.Activity.End();
    }

    public async Task SecureStorageStaysOnThisWatch()
    {
        // Act
        await storage.SetAsync("token", "1");

        // Assert
        await AssertIsExcludedAsync("sharedpref", "shared_prefs", "watchious_secure.xml");
    }

    public async Task RunningWorkoutStaysOnThisWatch()
    {
        // Act
        await health.RequestPermissions([new HealthPermissionDto { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read }]);
        await health.Activity.Start(ActivityType.Running, "Test run", new WorkoutOptions { ReplaceOtherAppsWorkout = true });

        // Assert
        await AssertIsExcludedAsync("file", "files", "Watchious/workout.json");
    }

    public void RulesOfAndroid11AreTheSame()
    {
        // Act
        var older = ReadExcluded("watchious_backup_rules");

        // Assert: once for the cloud and once for a transfer to another watch.
        Assert.NotEmpty(older);
        Assert.Equal(older.Concat(older), _excluded);
    }

    private async Task AssertIsExcludedAsync(string domain, string folder, string path)
    {
        Assert.Contains($"{domain}:{path}", _excluded);
        // Android writes preferences to their file a little later.
        await Eventually.IsTrueAsync(() => File.Exists(Path.Combine(Application.Context.DataDir!.AbsolutePath, folder, path)));
    }

    private static List<string> ReadExcluded(string name)
    {
        var resources = Application.Context.Resources!;
        var excluded = new List<string>();
        using var reader = resources.GetXml(resources.GetIdentifier(name, "xml", Application.Context.PackageName))!;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.Name == "exclude")
            {
                // The domain and the path: Android's reader finds no attribute of a resource by its name.
                excluded.Add($"{reader.GetAttribute(0)}:{reader.GetAttribute(1)}");
            }
        }

        return excluded;
    }
}
