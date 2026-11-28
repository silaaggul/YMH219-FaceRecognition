using OpenCvSharp;
using CvSize = OpenCvSharp.Size;

namespace FaceRecognitionApp.Services;

/// <summary>
/// Haar Cascade ile yüz bölgelerini bulur ve tanıma için yüzleri aynı boyuta/ışığa getirir.
/// </summary>
public sealed class FaceDetector : IDisposable
{
    /// <summary>Eğitimde ve tanımada kullanılan sabit yüz kenar uzunluğu (piksel).</summary>
    public const int FaceSide = 100;

    private readonly CascadeClassifier _cascade;

    private FaceDetector(CascadeClassifier cascade)
    {
        _cascade = cascade;
    }

    /// <summary>
    /// Assets klasöründeki Haar Cascade XML dosyasını yükler.
    /// Dosya yoksa veya yüklenemezse <see cref="FaceAppException"/> fırlatır.
    /// </summary>
    public static FaceDetector Load(string cascadeFileName)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Assets", cascadeFileName);
        if (!File.Exists(source))
        {
            throw new FaceAppException(
                "Yüz algılama model dosyası bulunamadı:" + Environment.NewLine + source +
                Environment.NewLine + Environment.NewLine +
                "Assets klasöründeki XML dosyasının derleme çıktısına kopyalandığından emin olun.");
        }

        foreach (var path in CandidatePaths(source, cascadeFileName))
        {
            CascadeClassifier? cascade = null;
            try
            {
                cascade = new CascadeClassifier();
                if (cascade.Load(path))
                {
                    return new FaceDetector(cascade);
                }
            }
            catch (OpenCvSharpException)
            {
                // Bu yol olmadı; sıradaki yol denenecek.
            }

            cascade?.Dispose();
        }

        throw new FaceAppException(
            "Yüz algılama modeli (Haar Cascade) yüklenemedi: " + source);
    }

    /// <summary>
    /// OpenCV, Windows'ta Türkçe karakter içeren yolları (Masaüstü, Kullanıcı adı vb.) bazen
    /// açamaz. Bu yüzden önce asıl yol, olmazsa yalnızca ASCII karakterli klasörlere kopya denenir.
    /// </summary>
    private static IEnumerable<string> CandidatePaths(string source, string fileName)
    {
        yield return source;

        var directories = new[]
        {
            Path.GetTempPath(),
            Environment.GetEnvironmentVariable("PUBLIC"),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
        };

        foreach (var directory in directories)
        {
            if (string.IsNullOrWhiteSpace(directory) || !directory.All(c => c < 128))
            {
                continue;
            }

            string target;
            try
            {
                Directory.CreateDirectory(directory);
                target = Path.Combine(directory, "ymh219_" + fileName);
                File.Copy(source, target, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            yield return target;
        }
    }

    /// <summary>BGR görüntüyü gri tonlamaya çevirir ve histogramı eşitler (ışık farklarını azaltır).</summary>
    public static Mat PrepareGray(Mat bgr)
    {
        using var gray = new Mat();
        Cv2.CvtColor(bgr, gray, ColorConversionCodes.BGR2GRAY);

        var equalized = new Mat();
        Cv2.EqualizeHist(gray, equalized);
        return equalized;
    }

    /// <summary>Gri (histogramı eşitlenmiş) görüntüdeki yüzleri bulur.</summary>
    public Rect[] Detect(Mat gray)
    {
        var minSide = Math.Max(30, gray.Width / 16);
        return _cascade.DetectMultiScale(
            gray, 1.1, 5, HaarDetectionTypes.ScaleImage, new CvSize(minSide, minSide));
    }

    /// <summary>Yüz bölgesini keser ve <see cref="FaceSide"/> x <see cref="FaceSide"/> boyutuna getirir.</summary>
    public static Mat ExtractFace(Mat grayEqualized, Rect region)
    {
        var bounded = Rect.Intersect(region, new Rect(0, 0, grayEqualized.Width, grayEqualized.Height));
        using var roi = new Mat(grayEqualized, bounded);

        var resized = new Mat();
        Cv2.Resize(roi, resized, new CvSize(FaceSide, FaceSide), 0, 0, InterpolationFlags.Area);
        return resized;
    }

    /// <summary>Birden fazla yüzden en büyüğünü seçer.</summary>
    public static Rect Largest(IEnumerable<Rect> faces)
    {
        return faces.OrderByDescending(r => r.Width * r.Height).First();
    }

    public void Dispose() => _cascade.Dispose();
}
