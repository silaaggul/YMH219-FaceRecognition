using OpenCvSharp;

namespace FaceRecognitionApp.Services;

/// <summary>
/// Yerel yüz örnek kümesini yönetir. Her etiket (kişi) için bir alt klasör bulunur:
/// <c>Dataset/Ali/20261128_140501123.png</c>
/// </summary>
public sealed class DatasetStore
{
    private const int MaxLabelLength = 40;

    public DatasetStore(string rootPath)
    {
        RootPath = rootPath;
        Directory.CreateDirectory(rootPath);
    }

    public string RootPath { get; }

    /// <summary>Etiket adını temizler. Geçersizse (boş, uzun, yasak karakter) null döner.</summary>
    public static string? NormalizeLabel(string? raw)
    {
        var label = (raw ?? string.Empty).Trim();
        if (label.Length == 0 || label.Length > MaxLabelLength)
        {
            return null;
        }

        if (label.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || label.EndsWith('.'))
        {
            return null;
        }

        return label;
    }

    /// <summary>Veri kümesindeki etiketleri (alt klasör adları) alfabetik sırayla döndürür.</summary>
    public IReadOnlyList<string> GetLabels()
    {
        return Directory.GetDirectories(RootPath)
            .Select(directory => Path.GetFileName(directory)!)
            .Where(name => !string.IsNullOrEmpty(name))
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Bir etiketin örnek dosyalarını döndürür.</summary>
    public IReadOnlyList<string> GetSampleFiles(string label)
    {
        var directory = Path.Combine(RootPath, label);
        if (!Directory.Exists(directory))
        {
            return Array.Empty<string>();
        }

        return Directory.GetFiles(directory)
            .Where(file =>
            {
                var extension = Path.GetExtension(file).ToLowerInvariant();
                return extension is ".png" or ".jpg" or ".jpeg" or ".bmp";
            })
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Kesilmiş yüz görüntüsünü ilgili etiketin klasörüne kaydeder ve dosya yolunu döndürür.</summary>
    public string SaveSample(string label, Mat face)
    {
        try
        {
            var directory = Path.Combine(RootPath, label);
            Directory.CreateDirectory(directory);

            var fileName = $"{DateTime.Now:yyyyMMdd_HHmmssfff}.png";
            var path = Path.Combine(directory, fileName);
            ImageFile.SavePng(path, face);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new FaceAppException("Örnek kaydedilemedi: " + ex.Message, ex);
        }
    }
}
