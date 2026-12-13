using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Unclutter.App.Services;

/// <summary>
/// Loads the icon shown next to an app from the file its uninstall entry points to.
/// </summary>
public sealed class AppIconService(ILogger<AppIconService> logger)
{
    private const uint IconSize = 32;

    /// <summary>Returns the icon of the given file, or null when it cannot be read. Call on the UI thread.</summary>
    public async Task<ImageSource?> LoadAsync(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return null;
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, IconSize, ThumbnailOptions.UseCurrentScale);
            if (thumbnail is null)
            {
                return null;
            }

            var image = new BitmapImage();
            await image.SetSourceAsync(thumbnail);
            return image;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not load the icon from {IconPath}", path);
            return null;
        }
    }
}
