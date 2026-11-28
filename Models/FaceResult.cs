using OpenCvSharp;

namespace FaceRecognitionApp.Models;

/// <summary>Bir yüz için tanıma durumu.</summary>
public enum FaceStatus
{
    /// <summary>Yüz algılandı fakat model henüz eğitilmediği için etiketlenemedi.</summary>
    Detected,

    /// <summary>Eğitilmiş etiketlerden biriyle eşleşti.</summary>
    Known,

    /// <summary>Eşik değerinden uzak olduğu için "Bilinmiyor" sayıldı.</summary>
    Unknown
}

/// <summary>Bir karede algılanan tek bir yüzün konumu ve tanıma sonucu.</summary>
public sealed class FaceResult
{
    public FaceResult(Rect region, FaceStatus status, string label, double? distance)
    {
        Region = region;
        Status = status;
        Label = label;
        Distance = distance;
    }

    /// <summary>Yüzün görüntüdeki dikdörtgeni (piksel).</summary>
    public Rect Region { get; }

    public FaceStatus Status { get; }

    /// <summary>Tahmin edilen etiket (kişi adı), "Bilinmiyor" veya "Yüz".</summary>
    public string Label { get; }

    /// <summary>LBPH mesafesi. Düşük değer = daha iyi eşleşme. Model yoksa null.</summary>
    public double? Distance { get; }

    /// <summary>Gösterim amaçlı güven yüzdesi: 100 − mesafe (0–100 arasına sıkıştırılır).</summary>
    public double? ConfidencePercent =>
        Distance is null ? null : Math.Clamp(100.0 - Distance.Value, 0.0, 100.0);
}
