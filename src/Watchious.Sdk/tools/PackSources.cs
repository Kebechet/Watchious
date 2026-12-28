using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

// Packs what a build on a remote Mac sends there, the files that are new or changed since the last upload
// (Watchious.Sdk.watchOS.Remote.targets, which MSBuild compiles this for). It writes the tar archive itself: Windows' own tar changes
// or crashes on names with letters that the computer's code page doesn't have.
public sealed class WatchiousPackSources : Task
{
    // In every archive, with the path of each file and link that is here now: the Mac deletes the others that it got before.
    private const string ListName = "./.watchious-files";

    // Since .NET 6. The .NET Framework, with which Visual Studio builds, doesn't tell a link's target, so links stay here then.
    private static readonly PropertyInfo LinkTarget = typeof(FileSystemInfo).GetProperty("LinkTarget");

    private readonly Dictionary<string, FileSystemInfo> _entries = new Dictionary<string, FileSystemInfo>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _links = new Dictionary<string, string>(StringComparer.Ordinal);

    [Required]
    public string SourceRoot { get; set; }

    // How the paths of files and folders end.
    [Required]
    public string[] NotSent { get; set; }

    // The last upload: its id, and the size and time of each file. Everything is packed without one.
    public string Manifest { get; set; }

    [Required]
    public string NewManifest { get; set; }

    [Required]
    public string Archive { get; set; }

    [Output]
    public string Upload { get; set; }

    // Empty when everything is packed.
    [Output]
    public string LastUpload { get; set; }

    [Output]
    public int FileCount { get; set; }

    [Output]
    public int ChangedCount { get; set; }

    [Output]
    public int DeletedCount { get; set; }

    public override bool Execute()
    {
        try
        {
            Pack();
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            Log.LogErrorFromException(exception);
        }

        return !Log.HasLoggedErrors;
    }

    private void Pack()
    {
        AddEntries(new DirectoryInfo(SourceRoot), ".");
        var descriptions = _entries.Keys.ToDictionary(path => path, Describe, StringComparer.Ordinal);
        var last = ReadManifest();
        var changed = descriptions.Where(entry => !last.TryGetValue(entry.Key, out var description) || description != entry.Value)
            .Select(entry => entry.Key).ToList();
        FileCount = _entries.Count;
        ChangedCount = changed.Count;
        DeletedCount = last.Keys.Count(path => !_entries.ContainsKey(path));
        Upload = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Path.GetDirectoryName(Archive));
        File.WriteAllBytes(NewManifest, ToLines(new[] { Upload }.Concat(descriptions.Select(entry => entry.Value + "|" + entry.Key))));
        WriteArchive(changed);
    }

    private void AddEntries(DirectoryInfo directory, string directoryPath)
    {
        foreach (var entry in directory.EnumerateFileSystemInfos())
        {
            var path = directoryPath + "/" + entry.Name;
            if (NotSent.Any(end => path.EndsWith("/" + end, StringComparison.Ordinal)))
            {
                continue;
            }

            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                if (LinkTarget is null)
                {
                    continue;
                }

                var target = (string)LinkTarget.GetValue(entry);
                if (target != null)
                {
                    _links.Add(path, target.Replace(Path.DirectorySeparatorChar, '/'));
                    _entries.Add(path, entry);
                    continue;
                }
            }

            var folder = entry as DirectoryInfo;
            if (folder is null)
            {
                _entries.Add(path, entry);
            }
            else
            {
                AddEntries(folder, path);
            }
        }
    }

    private string Describe(string path)
    {
        return _links.TryGetValue(path, out var target)
            ? "link " + target
            : ((FileInfo)_entries[path]).Length + " " + _entries[path].LastWriteTimeUtc.Ticks;
    }

    private Dictionary<string, string> ReadManifest()
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        LastUpload = "";
        var lines = File.Exists(Manifest) ? File.ReadAllLines(Manifest) : Array.Empty<string>();
        // Not one that was cut off while it was written.
        if (lines.Length == 0 || lines.Skip(1).Any(line => !line.Contains("|./")))
        {
            return entries;
        }

        foreach (var line in lines.Skip(1))
        {
            var place = line.IndexOf("|./", StringComparison.Ordinal);
            entries[line.Substring(place + 1)] = line.Substring(0, place);
        }

        LastUpload = lines[0];
        return entries;
    }

    private void WriteArchive(IEnumerable<string> paths)
    {
        using (var archive = File.Create(Archive))
        {
            WriteEntry(archive, ListName, ToLines(_entries.Keys), DateTime.UtcNow, '0');
            foreach (var path in paths)
            {
                if (_links.TryGetValue(path, out var target))
                {
                    WriteEntry(archive, path, Array.Empty<byte>(), _entries[path].LastWriteTimeUtc, '2', target);
                    continue;
                }

                try
                {
                    WriteEntry(archive, path, Read(_entries[path].FullName), _entries[path].LastWriteTimeUtc, '0');
                }
                catch (FileNotFoundException)
                {
                    // Deleted meanwhile, as an editor does with its temporary files. The next build tells the Mac.
                }
            }

            archive.Write(new byte[1024], 0, 1024);
        }
    }

    // Also a file that another program is writing to.
    private static byte[] Read(string file)
    {
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var content = new MemoryStream())
        {
            stream.CopyTo(content);
            return content.ToArray();
        }
    }

    // GNU's format, whose names are plain bytes: the Mac's tar converts the ones of the pax format to the locale, which over ssh is C.
    private static void WriteEntry(Stream archive, string path, byte[] content, DateTime time, char type, string target = "")
    {
        var name = Encoding.UTF8.GetBytes(path);
        var link = Encoding.UTF8.GetBytes(target);
        if (link.Length > 100)
        {
            WriteBlocks(archive, Encoding.ASCII.GetBytes("././@LongLink"), Array.Empty<byte>(), link.Concat(new byte[1]).ToArray(), time, 'K');
        }

        if (name.Length > 100)
        {
            WriteBlocks(archive, Encoding.ASCII.GetBytes("././@LongLink"), Array.Empty<byte>(), name.Concat(new byte[1]).ToArray(), time, 'L');
        }

        WriteBlocks(archive, name, link, content, time, type);
    }

    private static void WriteBlocks(Stream archive, byte[] name, byte[] link, byte[] content, DateTime time, char type)
    {
        var header = new byte[512];
        var seconds = Math.Max(0, new DateTimeOffset(time).ToUnixTimeSeconds());
        Array.Copy(name, header, Math.Min(name.Length, 100));
        // Everything may run on the Mac: Windows doesn't know which files are programs.
        Put(header, 100, "0000755\0" + "0000000\0" + "0000000\0" + ToOctal(content.Length, 11) + "\0" + ToOctal(seconds, 11) + "\0");
        Put(header, 148, "        " + type);
        Array.Copy(link, 0, header, 157, Math.Min(link.Length, 100));
        Put(header, 257, "ustar  \0");
        Put(header, 148, ToOctal(header.Sum(value => value), 6) + "\0 ");
        archive.Write(header, 0, header.Length);
        archive.Write(content, 0, content.Length);
        archive.Write(new byte[511], 0, (512 - content.Length % 512) % 512);
    }

    private static void Put(byte[] header, int place, string text)
    {
        Encoding.ASCII.GetBytes(text, 0, text.Length, header, place);
    }

    private static string ToOctal(long value, int length)
    {
        return Convert.ToString(value, 8).PadLeft(length, '0');
    }

    private static byte[] ToLines(IEnumerable<string> lines)
    {
        return Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n")));
    }
}
