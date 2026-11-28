using OpenCvSharp;
using OpenCvSharp.Face;
using CvSize = OpenCvSharp.Size;

namespace FaceRecognitionApp.Services;

/// <summary>Eğitim sonrası özet bilgi.</summary>
public sealed class TrainingSummary
{
    public TrainingSummary(IReadOnlyList<string> labels, int sampleCount)
    {
        Labels = labels;
        SampleCount = sampleCount;
    }

    public IReadOnlyList<string> Labels { get; }
    public int SampleCount { get; }
}

/// <summary>
/// LBPH (Local Binary Patterns Histograms) algoritmasıyla yüz tanıma.
/// Model, yerel örnek kümesinden bellekte eğitilir; küçük veri kümelerinde bir saniyeden kısa sürer.
/// </summary>
public sealed class FaceRecognizerService : IDisposable
{
    private LBPHFaceRecognizer? _model;
    private List<string> _labelNames = new();

    public bool IsTrained => _model is not null;

    public IReadOnlyList<string> LabelNames => _labelNames;

    /// <summary>
    /// Veri kümesindeki tüm örneklerle modeli yeniden eğitir.
    /// En az iki etiket (kişi) ve her birinde en az bir örnek gerekir.
    /// </summary>
    public TrainingSummary Train(DatasetStore store, FaceDetector detector)
    {
        var names = new List<string>();
        var images = new List<Mat>();
        var ids = new List<int>();

        try
        {
            foreach (var label in store.GetLabels())
            {
                var before = images.Count;
                foreach (var file in store.GetSampleFiles(label))
                {
                    var sample = LoadSample(file, detector);
                    if (sample is null)
                    {
                        continue;
                    }

                    images.Add(sample);
                    ids.Add(names.Count); // bu etiketin numarası = şu anki etiket sayısı
                }

                if (images.Count > before)
                {
                    names.Add(label);
                }
            }

            if (names.Count < 2)
            {
                throw new FaceAppException(
                    $"Tanıma için en az iki farklı etiket (kişi) ve her birinde örnek gerekir. " +
                    $"Şu an örneği olan etiket sayısı: {names.Count}. " +
                    "Etiket adı yazıp \"Örnek Ekle\" ile her kişi için birkaç örnek ekleyin.");
            }

            var model = LBPHFaceRecognizer.Create();
            try
            {
                model.Train(images, ids);
            }
            catch (OpenCvSharpException ex)
            {
                model.Dispose();
                throw new FaceAppException("Model eğitilemedi: " + ex.Message, ex);
            }

            _model?.Dispose();
            _model = model;
            _labelNames = names;

            return new TrainingSummary(names, images.Count);
        }
        finally
        {
            foreach (var image in images)
            {
                image.Dispose();
            }
        }
    }

    /// <summary>
    /// Hazırlanmış (100x100, gri) bir yüz için en yakın etiketi ve LBPH mesafesini döndürür.
    /// Mesafe ne kadar küçükse eşleşme o kadar iyidir.
    /// </summary>
    public (string Label, double Distance) Predict(Mat face)
    {
        if (_model is null)
        {
            throw new FaceAppException("Model henüz eğitilmedi.");
        }

        _model.Predict(face, out var id, out var distance);
        var label = id >= 0 && id < _labelNames.Count ? _labelNames[id] : "?";
        return (label, distance);
    }

    private static Mat? LoadSample(string file, FaceDetector detector)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        using var decoded = Cv2.ImDecode(bytes, ImreadModes.Grayscale);
        if (decoded.Empty())
        {
            return null;
        }

        // Uygulamanın kendi kaydettiği örnekler zaten hazırdır.
        if (decoded.Width == FaceDetector.FaceSide && decoded.Height == FaceDetector.FaceSide)
        {
            return decoded.Clone();
        }

        // Klasöre elle konulmuş bir fotoğraf: yüzü bul, kes ve normalleştir.
        using var equalized = new Mat();
        Cv2.EqualizeHist(decoded, equalized);

        var faces = detector.Detect(equalized);
        if (faces.Length > 0)
        {
            return FaceDetector.ExtractFace(equalized, FaceDetector.Largest(faces));
        }

        var resized = new Mat();
        Cv2.Resize(
            equalized, resized, new CvSize(FaceDetector.FaceSide, FaceDetector.FaceSide), 0, 0, InterpolationFlags.Area);
        return resized;
    }

    public void Dispose()
    {
        _model?.Dispose();
        _model = null;
    }
}
