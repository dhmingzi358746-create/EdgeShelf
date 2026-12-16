using System.IO;
using System.Windows.Media.Imaging;
using TerraPDF.Core;
using TerraPDF.Helpers;

namespace EdgeShelf.Services;

public static class ImagePdfService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff"
    };

    public static bool IsSupportedImage(string path) =>
        SupportedExtensions.Contains(Path.GetExtension(path));

    public static void CreatePdf(IReadOnlyList<string> imagePaths, string outputPath)
    {
        if (imagePaths.Count == 0)
        {
            throw new ArgumentException("At least one image is required.", nameof(imagePaths));
        }

        var images = imagePaths.Select(ReadPdfImage).ToArray();

        Document.Create(document =>
        {
            foreach (var image in images)
            {
                document.Page(page =>
                {
                    var landscape = image.Width > image.Height;
                    page.Size(landscape ? PageSize.Landscape(PageSize.A4) : PageSize.A4);
                    page.Margin(18);
                    page.PageColor(TerraPDF.Helpers.Color.White);
                    page.Content()
                        .AlignCenter()
                        .AlignMiddle()
                        .Image(image.Data);
                });
            }
        }).PublishPdf(outputPath);
    }

    private static (byte[] Data, int Width, int Height) ReadPdfImage(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Image not found: {Path.GetFileName(path)}", path);
        }

        var source = File.ReadAllBytes(path);
        using var stream = new MemoryStream(source, writable: false);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count == 0)
        {
            throw new InvalidDataException($"No image frame was found in {Path.GetFileName(path)}.");
        }

        var frame = decoder.Frames[0];
        var extension = Path.GetExtension(path);
        if (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return (source, frame.PixelWidth, frame.PixelHeight);
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(frame));
        using var output = new MemoryStream();
        encoder.Save(output);
        return (output.ToArray(), frame.PixelWidth, frame.PixelHeight);
    }
}
