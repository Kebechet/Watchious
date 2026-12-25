namespace Watchious.Images;

// A setting or a file that an icon or an image can't be drawn from, reported as a build error.
public sealed class ImageException(string message) : Exception(message);
