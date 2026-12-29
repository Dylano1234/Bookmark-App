using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Bookmark_App.Services;

internal static class CoverFile
{
    internal static bool Supports(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif";

    internal static byte[]? Read(string path, Func<byte[], byte[]> prepare)
    {
        try
        {
            var bytes = prepare(File.ReadAllBytes(path));
            using var stream = new MemoryStream(bytes);
            // Decode before replacing the current cover, including for renamed or damaged files.
            _ = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            return bytes;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
            or SixLabors.ImageSharp.ImageFormatException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException)
        {
            AppDialog.Show("Choose a readable JPG, PNG, BMP or GIF image.", "Could not load cover", MessageBoxImage.Warning);
            return null;
        }
    }
}
