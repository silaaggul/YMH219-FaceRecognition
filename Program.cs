namespace FaceRecognitionApp;

internal static class Program
{
    /// <summary>
    /// Uygulamanın giriş noktası.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        // Yüksek DPI, görsel stiller ve varsayılan font ayarları (.NET 6+ WinForms)
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
