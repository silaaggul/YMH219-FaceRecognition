namespace FaceRecognitionApp.Services;

/// <summary>
/// Kamera, model veya veri kümesi kaynaklı hataları, kullanıcıya doğrudan
/// gösterilebilecek anlaşılır bir mesajla taşır.
/// </summary>
public sealed class FaceAppException : Exception
{
    public FaceAppException(string message) : base(message)
    {
    }

    public FaceAppException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
