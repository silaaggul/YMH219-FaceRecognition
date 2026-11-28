using OpenCvSharp;
using CvSize = OpenCvSharp.Size;

namespace FaceRecognitionApp.Services;

/// <summary>
/// Görüntü dosyası okuma/yazma yardımcıları. OpenCV'nin ImRead/ImWrite fonksiyonları
/// Windows'ta Türkçe karakterli yollarda sorun çıkarabildiği için dosya baytları
/// .NET ile okunur/yazılır, OpenCV yalnızca kodlama/çözme için kullanılır.
/// </summary>
public static class ImageFile
{
    /// <summary>Renkli (BGR) görüntü yükler; genişliği <paramref name="maxWidth"/> değerinden büyükse küçültür.</summary>
    public static Mat Load(string path, int maxWidth)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new FaceAppException("Görüntü dosyası okunamadı: " + ex.Message, ex);
        }

        var image = Cv2.ImDecode(bytes, ImreadModes.Color);
        if (image.Empty())
        {
            image.Dispose();
            throw new FaceAppException("Dosya geçerli bir görüntü değil (jpg, png, bmp bekleniyor): " + path);
        }

        if (image.Width <= maxWidth)
        {
            return image;
        }

        var height = (int)Math.Round(image.Height * (double)maxWidth / image.Width);
        var resized = new Mat();
        Cv2.Resize(image, resized, new CvSize(maxWidth, height), 0, 0, InterpolationFlags.Area);
        image.Dispose();
        return resized;
    }

    /// <summary>Görüntüyü PNG olarak kaydeder.</summary>
    public static void SavePng(string path, Mat image)
    {
        if (!Cv2.ImEncode(".png", image, out var buffer))
        {
            throw new FaceAppException("Görüntü PNG olarak kodlanamadı.");
        }

        File.WriteAllBytes(path, buffer);
    }
}
