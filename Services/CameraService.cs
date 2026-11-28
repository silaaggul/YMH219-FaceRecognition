using OpenCvSharp;

namespace FaceRecognitionApp.Services;

/// <summary>
/// OpenCV VideoCapture sınıfını sarmalar: kamerayı açar, kare okur ve kapatır.
/// </summary>
public sealed class CameraService : IDisposable
{
    private VideoCapture? _capture;

    /// <summary>Üst üste başarısız okunan kare sayısı (kamera koptuysa artar).</summary>
    public int FailedReads { get; private set; }

    public bool IsOpen => _capture is not null && _capture.IsOpened();

    /// <summary>Verilen numaralı kamerayı açar. Açılamazsa <see cref="FaceAppException"/> fırlatır.</summary>
    public void Open(int index)
    {
        Close();

        VideoCapture? capture = null;
        try
        {
            // Windows'ta DirectShow genellikle daha hızlı ve kararlı açılır; olmazsa varsayılan sürücü denenir.
            capture = new VideoCapture(index, VideoCaptureAPIs.DSHOW);
            if (!capture.IsOpened())
            {
                capture.Dispose();
                capture = new VideoCapture(index);
            }

            if (!capture.IsOpened())
            {
                capture.Dispose();
                throw new FaceAppException(
                    $"Kamera {index} açılamadı. Kameranın bağlı olduğundan, başka bir uygulama tarafından " +
                    "kullanılmadığından ve Windows Ayarlar > Gizlilik ve güvenlik > Kamera bölümünde " +
                    "masaüstü uygulamalarının kameraya erişimine izin verildiğinden emin olun. " +
                    "Kamera yoksa \"Görüntü Seç\" ile dosyadan devam edebilirsiniz.");
            }

            // Algılama hızı için makul bir çözünürlük iste (kamera desteklemezse yok sayılır).
            capture.Set(VideoCaptureProperties.FrameWidth, 640);
            capture.Set(VideoCaptureProperties.FrameHeight, 480);

            _capture = capture;
            FailedReads = 0;
        }
        catch (FaceAppException)
        {
            throw;
        }
        catch (Exception ex)
        {
            capture?.Dispose();
            throw new FaceAppException(
                "Kamera başlatılamadı. OpenCV yerel kütüphaneleri yüklenemedi veya kamera hatası oluştu: " +
                ex.Message, ex);
        }
    }

    /// <summary>Kameradan bir kare okur. Başarısızsa false döner.</summary>
    public bool TryRead(Mat frame)
    {
        if (_capture is null || !_capture.IsOpened())
        {
            return false;
        }

        if (!_capture.Read(frame) || frame.Empty())
        {
            FailedReads++;
            return false;
        }

        FailedReads = 0;
        return true;
    }

    public void Close()
    {
        if (_capture is null)
        {
            return;
        }

        try
        {
            _capture.Release();
        }
        finally
        {
            _capture.Dispose();
            _capture = null;
            FailedReads = 0;
        }
    }

    public void Dispose() => Close();
}
