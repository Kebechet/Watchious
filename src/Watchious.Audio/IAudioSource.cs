namespace Watchious.Audio;

/// <summary>Something that IAudioManager.CreatePlayer can play, such as a recording.</summary>
public interface IAudioSource
{
    /// <summary>Opens the sound.</summary>
    /// <returns>The stream, which the caller closes.</returns>
    Stream GetAudioStream();
}

/// <summary>A sound in a file, which IAudioRecorder.StopAsync returns.</summary>
/// <param name="filePath">The file's full path.</param>
public sealed class FileAudioSource(string filePath) : IAudioSource
{
    /// <summary>Where the file is.</summary>
    /// <returns>Its full path.</returns>
    public string GetFilePath()
    {
        return filePath;
    }

    /// <inheritdoc />
    public Stream GetAudioStream()
    {
        return File.OpenRead(filePath);
    }
}
