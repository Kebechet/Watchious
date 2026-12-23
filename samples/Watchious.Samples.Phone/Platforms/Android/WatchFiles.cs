using Android.Gms.Extensions;
using Android.Gms.Wearable;
using Android.Runtime;
using Application = Android.App.Application;

namespace Watchious.Samples.Phone.Platforms.Android;

// The files that the watch transferred, from the Data Layer, where each is the asset "file" of a data item.
internal static class WatchFiles
{
    // Deletes them there, as a phone app has to do when it has taken a file: otherwise both devices keep it.
    public static async Task<IReadOnlyList<(string Name, byte[] Content)>> TakeAsync()
    {
        var dataClient = WearableClass.GetDataClient(Application.Context);
        var localNode = await WearableClass.GetNodeClient(Application.Context).GetLocalNode().AsAsync<INode>();
        var files = new List<(string, byte[])>();
        var items = await dataClient.GetDataItems().AsAsync<DataItemBuffer>();
        try
        {
            foreach (var item in Enumerable.Range(0, items.Count).Select(index => items.Get(index).JavaCast<IDataItem>()!))
            {
                if (item.Uri.Path?.StartsWith("/file/", StringComparison.Ordinal) != true || item.Uri.Host == localNode.Id)
                {
                    continue;
                }

                var dataMap = DataMapItem.FromDataItem(item).DataMap;
                using var response = await dataClient.GetFdForAsset(dataMap.GetAsset("file")!).AsAsync<DataClient.GetFdForAssetResponse>();
                using var content = new MemoryStream();
                await response.InputStream!.CopyToAsync(content);
                files.Add((dataMap.GetString("filename") ?? "file", content.ToArray()));
                await dataClient.DeleteDataItems(item.Uri).AsAsync();
            }
        }
        finally
        {
            items.Release();
        }

        return files;
    }
}
