using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using FaceRecognitionApp.Models;
using FaceRecognitionApp.Services;
using OpenCvSharp.Extensions;
using Mat = OpenCvSharp.Mat;

namespace FaceRecognitionApp;

/// <summary>
/// Ana pencere: sol tarafta kamera/görüntü önizlemesi, sağ tarafta kaynak seçimi,
/// örnek ekleme/eğitim ve tanıma sonucu bölümleri bulunur.
/// </summary>
public sealed class MainForm : Form
{
    private const string CascadeFileName = "haarcascade_frontalface_default.xml";
    private const int MaxImageWidth = 1280;

    /// <summary>Önizlemenin hangi kaynaktan beslendiği.</summary>
    private enum SourceMode
    {
        None,
        Camera,
        Image
    }

    // ---- İş mantığı nesneleri ----
    private readonly CameraService _camera = new();
    private readonly FaceRecognizerService _recognizer = new();
    private readonly DatasetStore _store;
    private FaceDetector? _detector;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 40 };
    private SourceMode _mode = SourceMode.None;
    private Mat? _lastFrame;
    private string _sourceName = string.Empty;
    private bool _processing;

    // ---- Arayüz kontrolleri ----
    private readonly Label _banner = new();
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _statusLabel = new();
    private readonly PictureBox _picture = new();

    private readonly NumericUpDown _numCamera = new();
    private readonly Button _btnStartCamera = new();
    private readonly Button _btnStopCamera = new();
    private readonly Button _btnChooseImage = new();

    private readonly TextBox _txtLabel = new();
    private readonly Button _btnAddSample = new();
    private readonly Button _btnTrain = new();
    private readonly Button _btnOpenFolder = new();
    private readonly Label _lblDataset = new();

    private readonly NumericUpDown _numThreshold = new();
    private readonly TextBox _txtResult = new();

    public MainForm()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "YMH219 – OpenCV ile Yüz Algılama ve Tanıma";
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(1180, 720);
        MinimumSize = new Size(1000, 640);
        StartPosition = FormStartPosition.CenterScreen;

        var datasetPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "YMH219-FaceRecognition",
            "Dataset");
        _store = new DatasetStore(datasetPath);

        BuildLayout();

        _timer.Tick += OnCameraTick;
        _picture.Image = CreatePlaceholder("Kamerayı başlatın veya bir görüntü seçin");

        SetMode(SourceMode.None);
        RefreshDatasetSummary();
    }

    // =====================================================================
    //  Başlangıç / kapanış
    // =====================================================================

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        try
        {
            _detector = FaceDetector.Load(CascadeFileName);
        }
        catch (Exception ex)
        {
            var hint = ex is DllNotFoundException or TypeInitializationException or BadImageFormatException
                ? Environment.NewLine + Environment.NewLine +
                  "OpenCV yerel kütüphaneleri yüklenemedi. \"Microsoft Visual C++ Redistributable (x64)\" " +
                  "kurulu olmalı ve uygulama x64 olarak çalışmalıdır (ARM tabanlı Windows'ta x64 .NET SDK kullanın)."
                : string.Empty;

            ShowError("Yüz algılama modeli başlatılamadı:" + Environment.NewLine + Environment.NewLine + ex.Message + hint);
            UpdateButtons();
            return;
        }

        // Daha önce örnek eklenmişse model sessizce hazırlanır.
        try
        {
            _recognizer.Train(_store, _detector);
            SetStatus("Mevcut örneklerle model eğitildi.");
        }
        catch (Exception ex) when (ex is FaceAppException or OpenCvSharp.OpenCvSharpException)
        {
            SetStatus("Hazır. Tanıma için en az iki kişi için örnek ekleyip modeli eğitin.");
        }

        RefreshDatasetSummary();
        UpdateButtons();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        _camera.Dispose();
        _lastFrame?.Dispose();
        _recognizer.Dispose();
        _detector?.Dispose();
        base.OnFormClosed(e);
    }

    // =====================================================================
    //  Arayüz kurulumu
    // =====================================================================

    private void BuildLayout()
    {
        SuspendLayout();

        _banner.Dock = DockStyle.Fill;
        _banner.TextAlign = ContentAlignment.MiddleLeft;
        _banner.Font = new Font("Segoe UI Semibold", 11.5F);
        _banner.ForeColor = Color.White;
        _banner.Padding = new Padding(14, 0, 0, 0);
        _banner.Margin = new Padding(0);

        _picture.Dock = DockStyle.Fill;
        _picture.SizeMode = PictureBoxSizeMode.Zoom;
        _picture.BackColor = Color.FromArgb(24, 24, 27);
        _picture.Margin = new Padding(0, 0, 8, 0);

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(8),
            Margin = new Padding(0)
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 390F));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        body.Controls.Add(_picture, 0, 0);
        body.Controls.Add(BuildSidePanel(), 1, 0);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.Controls.Add(_banner, 0, 0);
        root.Controls.Add(body, 0, 1);

        _statusLabel.Text = "Hazır";
        _statusStrip.Items.Add(_statusLabel);

        Controls.Add(root);
        Controls.Add(_statusStrip);
        root.BringToFront();

        ResumeLayout(true);
    }

    private Control BuildSidePanel()
    {
        // Kaynak
        _numCamera.Minimum = 0;
        _numCamera.Maximum = 9;
        _numCamera.Value = 0;
        _numCamera.Width = 56;
        _numCamera.Margin = new Padding(0, 3, 14, 6);

        ConfigureButton(_btnStartCamera, "Kamera Başlat", OnStartCameraClick);
        ConfigureButton(_btnStopCamera, "Kamera Durdur", OnStopCameraClick);
        ConfigureButton(_btnChooseImage, "Görüntü Seç…", OnChooseImageClick);

        var cameraNumberLabel = new Label
        {
            Text = "Kamera no:",
            AutoSize = true,
            Margin = new Padding(0, 7, 6, 6)
        };

        var sourceRow = CreateFlow(cameraNumberLabel, _numCamera);
        var sourceButtons = CreateFlow(_btnStartCamera, _btnStopCamera, _btnChooseImage);
        var sourceGroup = CreateGroup("1) Kaynak", sourceRow, sourceButtons);

        // Egitim verisi
        _txtLabel.Width = 190;
        _txtLabel.MaxLength = 40;
        _txtLabel.Margin = new Padding(0, 3, 10, 6);

        ConfigureButton(_btnAddSample, "Örnek Ekle", OnAddSampleClick);
        ConfigureButton(_btnTrain, "Modeli Eğit", OnTrainClick);
        ConfigureButton(_btnOpenFolder, "Veri Klasörünü Aç", OnOpenFolderClick);

        var labelCaption = new Label
        {
            Text = "Etiket / kişi adı:",
            AutoSize = true,
            Margin = new Padding(0, 7, 6, 6)
        };

        _lblDataset.AutoSize = true;
        _lblDataset.MaximumSize = new Size(320, 0);
        _lblDataset.Margin = new Padding(0, 4, 0, 8);

        var hint = new Label
        {
            Text = "Kamera açıkken (veya görüntü seçiliyken) etiket yazıp \"Örnek Ekle\"ye basın. " +
                   "Her kişi için farklı açı/ifadeyle 10–20 örnek ekleyin, en az iki kişi gerekir.",
            AutoSize = true,
            MaximumSize = new Size(320, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 8)
        };

        var datasetGroup = CreateGroup(
            "2) Yüz örnekleri ve eğitim",
            hint,
            CreateFlow(labelCaption, _txtLabel),
            CreateFlow(_btnAddSample, _btnTrain, _btnOpenFolder),
            _lblDataset);

        // Tanima
        _numThreshold.Minimum = 10;
        _numThreshold.Maximum = 200;
        _numThreshold.Value = 80;
        _numThreshold.Width = 70;
        _numThreshold.Margin = new Padding(0, 3, 10, 6);
        _numThreshold.ValueChanged += (_, _) =>
        {
            if (_mode == SourceMode.Image)
            {
                ReprocessImage();
            }
        };

        var thresholdLabel = new Label
        {
            Text = "Eşik (mesafe):",
            AutoSize = true,
            Margin = new Padding(0, 7, 6, 6)
        };
        var thresholdHint = new Label
        {
            Text = "Mesafe bu değerden küçükse yüz tanınır; büyükse \"Bilinmiyor\" yazılır. " +
                   "Güven % = 100 − mesafe.",
            AutoSize = true,
            MaximumSize = new Size(320, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 8)
        };

        _txtResult.Multiline = true;
        _txtResult.ReadOnly = true;
        _txtResult.ScrollBars = ScrollBars.Vertical;
        _txtResult.BackColor = SystemColors.Window;
        _txtResult.Dock = DockStyle.Fill;
        _txtResult.Height = 110;
        _txtResult.Margin = new Padding(0, 0, 0, 4);
        _txtResult.Text = "Henüz yüz algılanmadı.";

        var recognitionGroup = CreateGroup(
            "3) Tanıma sonucu",
            CreateFlow(thresholdLabel, _numThreshold),
            thresholdHint,
            _txtResult);

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            Margin = new Padding(0)
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        stack.Controls.Add(sourceGroup);
        stack.Controls.Add(datasetGroup);
        stack.Controls.Add(recognitionGroup);

        var host = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true
        };
        host.Controls.Add(stack);
        return host;
    }

    /// <summary>Başlıklı bir grup kutusu oluşturur; verilen kontroller üst üste dizilir.</summary>
    private static GroupBox CreateGroup(string title, params Control[] rows)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            Margin = new Padding(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        foreach (var row in rows)
        {
            row.Dock = DockStyle.Fill;
            layout.Controls.Add(row);
        }

        var group = new GroupBox
        {
            Text = title,
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 6, 10, 6),
            Margin = new Padding(0, 0, 0, 10)
        };
        group.Controls.Add(layout);
        return group;
    }

    private static FlowLayoutPanel CreateFlow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = true,
            Margin = new Padding(0)
        };
        flow.Controls.AddRange(controls);
        return flow;
    }

    private static void ConfigureButton(Button button, string text, EventHandler onClick)
    {
        button.Text = text;
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(100, 34);
        button.Padding = new Padding(6, 0, 6, 0);
        button.Margin = new Padding(0, 0, 8, 6);
        button.Click += onClick;
    }

    private static Bitmap CreatePlaceholder(string text)
    {
        var bitmap = new Bitmap(640, 480);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.FromArgb(24, 24, 27));
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var font = new Font("Segoe UI", 16F);
        using var brush = new SolidBrush(Color.FromArgb(161, 161, 170));
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        graphics.DrawString(text, font, brush, new RectangleF(0, 0, 640, 480), format);
        return bitmap;
    }

    // =====================================================================
    //  Kaynak: kamera ve görüntü dosyası
    // =====================================================================

    private void OnStartCameraClick(object? sender, EventArgs e)
    {
        if (_detector is null)
        {
            ShowError("Yüz algılama modeli yüklenemediği için kamera başlatılamaz.");
            return;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            _camera.Open((int)_numCamera.Value);
        }
        catch (FaceAppException ex)
        {
            Cursor = Cursors.Default;
            ShowError(ex.Message);
            return;
        }
        finally
        {
            Cursor = Cursors.Default;
        }

        _lastFrame?.Dispose();
        _lastFrame = null;
        _sourceName = $"Kamera {(int)_numCamera.Value}";
        SetMode(SourceMode.Camera);
        _timer.Start();
    }

    private void OnStopCameraClick(object? sender, EventArgs e)
    {
        StopCamera();
        SetStatus("Kamera durduruldu.");
    }

    private void StopCamera()
    {
        _timer.Stop();
        _camera.Close();

        if (_mode == SourceMode.Camera)
        {
            SetMode(SourceMode.None);
        }
    }

    private void OnChooseImageClick(object? sender, EventArgs e)
    {
        if (_detector is null)
        {
            ShowError("Yüz algılama modeli yüklenemediği için görüntü işlenemez.");
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "Yüz içeren bir görüntü seçin",
            Filter = "Görüntü dosyaları|*.jpg;*.jpeg;*.png;*.bmp|Tüm dosyalar|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        Mat image;
        try
        {
            image = ImageFile.Load(dialog.FileName, MaxImageWidth);
        }
        catch (FaceAppException ex)
        {
            ShowError(ex.Message);
            return;
        }

        StopCamera();
        _lastFrame?.Dispose();
        _lastFrame = image;
        _sourceName = Path.GetFileName(dialog.FileName);
        SetMode(SourceMode.Image);
        ReprocessImage();
    }

    private void OnCameraTick(object? sender, EventArgs e)
    {
        if (_processing || !_camera.IsOpen)
        {
            return;
        }

        _processing = true;
        try
        {
            using var frame = new Mat();
            if (!_camera.TryRead(frame))
            {
                if (_camera.FailedReads >= 30)
                {
                    StopCamera();
                    ShowError(
                        "Kameradan görüntü alınamıyor. Kamera başka bir uygulama tarafından kullanılıyor " +
                        "veya bağlantısı kesilmiş olabilir.");
                }

                return;
            }

            _lastFrame?.Dispose();
            _lastFrame = frame.Clone();
            ProcessFrame(frame);
        }
        catch (Exception ex) when (ex is FaceAppException or OpenCvSharp.OpenCvSharpException)
        {
            StopCamera();
            ShowError("Kare işlenirken hata oluştu: " + ex.Message);
        }
        finally
        {
            _processing = false;
        }
    }

    private void ReprocessImage()
    {
        if (_lastFrame is null || _lastFrame.IsDisposed)
        {
            return;
        }

        try
        {
            ProcessFrame(_lastFrame);
        }
        catch (Exception ex) when (ex is FaceAppException or OpenCvSharp.OpenCvSharpException)
        {
            ShowError("Görüntü işlenirken hata oluştu: " + ex.Message);
        }
    }

    // =====================================================================
    //  Algılama, tanıma ve çizim
    // =====================================================================

    private void ProcessFrame(Mat frame)
    {
        if (_detector is null)
        {
            return;
        }

        var results = new List<FaceResult>();
        var threshold = (double)_numThreshold.Value;

        using (var gray = FaceDetector.PrepareGray(frame))
        {
            foreach (var region in _detector.Detect(gray))
            {
                if (_recognizer.IsTrained)
                {
                    using var face = FaceDetector.ExtractFace(gray, region);
                    var (label, distance) = _recognizer.Predict(face);
                    var known = distance <= threshold;
                    results.Add(new FaceResult(
                        region,
                        known ? FaceStatus.Known : FaceStatus.Unknown,
                        known ? label : "Bilinmiyor",
                        distance));
                }
                else
                {
                    results.Add(new FaceResult(region, FaceStatus.Detected, "Yüz", null));
                }
            }
        }

        ShowFrame(frame, results);
        ShowResults(results);
    }

    private void ShowFrame(Mat frame, IReadOnlyList<FaceResult> results)
    {
        var bitmap = BitmapConverter.ToBitmap(frame);

        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            var scale = Math.Max(1f, bitmap.Width / 640f);
            using var font = new Font("Segoe UI", 15f * scale, FontStyle.Bold, GraphicsUnit.Pixel);

            foreach (var result in results)
            {
                var color = result.Status switch
                {
                    FaceStatus.Known => Color.FromArgb(22, 163, 74),
                    FaceStatus.Unknown => Color.FromArgb(220, 38, 38),
                    _ => Color.FromArgb(37, 99, 235)
                };

                using var pen = new Pen(color, 3f * scale);
                var region = result.Region;
                graphics.DrawRectangle(pen, region.X, region.Y, region.Width, region.Height);

                var caption = DescribeShort(result);
                var size = graphics.MeasureString(caption, font);
                var top = Math.Max(0f, region.Y - size.Height);

                using var background = new SolidBrush(color);
                graphics.FillRectangle(background, region.X, top, size.Width, size.Height);
                graphics.DrawString(caption, font, Brushes.White, region.X, top);
            }
        }

        var previous = _picture.Image;
        _picture.Image = bitmap;
        previous?.Dispose();
    }

    private static string DescribeShort(FaceResult result)
    {
        return result.Status switch
        {
            FaceStatus.Known => $"{result.Label}  %{result.ConfidencePercent:0}",
            FaceStatus.Unknown => $"Bilinmiyor  (mesafe {result.Distance:0})",
            _ => "Yüz algılandı"
        };
    }

    private void ShowResults(IReadOnlyList<FaceResult> results)
    {
        string text;
        if (results.Count == 0)
        {
            text = "Yüz algılanmadı.";
        }
        else
        {
            var lines = new List<string>();
            for (var i = 0; i < results.Count; i++)
            {
                var result = results[i];
                lines.Add(result.Status switch
                {
                    FaceStatus.Known =>
                        $"Yüz {i + 1}: {result.Label} – güven %{result.ConfidencePercent:0} (mesafe {result.Distance:0.0})",
                    FaceStatus.Unknown =>
                        $"Yüz {i + 1}: Bilinmiyor – en yakın eşleşme uzak (mesafe {result.Distance:0.0})",
                    _ => $"Yüz {i + 1}: algılandı (model eğitilmedi, etiket yok)"
                });
            }

            text = string.Join(Environment.NewLine, lines);
        }

        if (_txtResult.Text != text)
        {
            _txtResult.Text = text;
        }
    }

    // =====================================================================
    //  Örnek ekleme ve eğitim
    // =====================================================================

    private void OnAddSampleClick(object? sender, EventArgs e)
    {
        if (_detector is null)
        {
            ShowError("Yüz algılama modeli yüklenemediği için örnek eklenemez.");
            return;
        }

        var label = DatasetStore.NormalizeLabel(_txtLabel.Text);
        if (label is null)
        {
            ShowWarning(
                "Geçerli bir etiket (kişi adı) yazın. En fazla 40 karakter olmalı ve " +
                "dosya adında kullanılamayan karakterler (\\ / : * ? \" < > |) içermemelidir.");
            _txtLabel.Focus();
            return;
        }

        if (_lastFrame is null || _lastFrame.IsDisposed)
        {
            ShowWarning("Önce kamerayı başlatın veya bir görüntü seçin.");
            return;
        }

        try
        {
            using var gray = FaceDetector.PrepareGray(_lastFrame);
            var faces = _detector.Detect(gray);
            if (faces.Length == 0)
            {
                ShowWarning("Görüntüde yüz algılanamadı. Yüzünüzü kameraya dönün, ışığı artırın ve tekrar deneyin.");
                return;
            }

            using var face = FaceDetector.ExtractFace(gray, FaceDetector.Largest(faces));
            _store.SaveSample(label, face);

            var count = _store.GetSampleFiles(label).Count;
            var extra = faces.Length > 1 ? " (birden fazla yüz vardı, en büyüğü kullanıldı)" : string.Empty;
            SetStatus($"Örnek eklendi: {label} – toplam {count} örnek{extra}. Bitince \"Modeli Eğit\"e basın.");
        }
        catch (Exception ex) when (ex is FaceAppException or OpenCvSharp.OpenCvSharpException)
        {
            ShowError(ex.Message);
        }

        RefreshDatasetSummary();
    }

    private void OnTrainClick(object? sender, EventArgs e)
    {
        if (_detector is null)
        {
            ShowError("Yüz algılama modeli yüklenemediği için model eğitilemez.");
            return;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            var summary = _recognizer.Train(_store, _detector);
            SetStatus(
                $"Model eğitildi: {summary.Labels.Count} kişi, {summary.SampleCount} örnek " +
                $"({string.Join(", ", summary.Labels)}).");
        }
        catch (FaceAppException ex)
        {
            ShowWarning(ex.Message);
        }
        catch (Exception ex)
        {
            // Arayüz sınırında: yerel kütüphane/model hataları uygulamayı kapatmasın.
            ShowError("Model eğitilirken hata oluştu: " + ex.Message);
        }
        finally
        {
            Cursor = Cursors.Default;
        }

        RefreshDatasetSummary();
        if (_mode == SourceMode.Image)
        {
            ReprocessImage();
        }
    }

    private void OnOpenFolderClick(object? sender, EventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = _store.RootPath, UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            ShowError("Klasör açılamadı: " + ex.Message + Environment.NewLine + _store.RootPath);
        }
    }

    private void RefreshDatasetSummary()
    {
        var lines = new List<string>();
        foreach (var label in _store.GetLabels())
        {
            lines.Add($"• {label}: {_store.GetSampleFiles(label).Count} örnek");
        }

        var samples = lines.Count == 0 ? "Henüz örnek yok." : string.Join(Environment.NewLine, lines);
        var model = _recognizer.IsTrained
            ? $"Model: eğitildi ({_recognizer.LabelNames.Count} kişi)"
            : "Model: henüz eğitilmedi";

        _lblDataset.Text = samples + Environment.NewLine + Environment.NewLine + model;
    }

    // =====================================================================
    //  Durum yönetimi ve yardımcılar
    // =====================================================================

    private void SetMode(SourceMode mode)
    {
        _mode = mode;

        switch (mode)
        {
            case SourceMode.Camera:
                SetBanner($"{_sourceName} açık – canlı yüz algılama ve tanıma", "#15803D");
                SetStatus("Kamera çalışıyor.");
                break;
            case SourceMode.Image:
                SetBanner($"Görüntü gösteriliyor: {_sourceName}", "#1D4ED8");
                SetStatus("Görüntü işlendi.");
                break;
            default:
                SetBanner("Kaynak seçilmedi – kamerayı başlatın veya bir görüntü seçin", "#475569");
                var old = _picture.Image;
                _picture.Image = CreatePlaceholder("Kamerayı başlatın veya bir görüntü seçin");
                old?.Dispose();
                _txtResult.Text = "Henüz yüz algılanmadı.";
                break;
        }

        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var ready = _detector is not null;
        var cameraOn = _mode == SourceMode.Camera;

        _btnStartCamera.Enabled = ready && !cameraOn;
        _numCamera.Enabled = !cameraOn;
        _btnStopCamera.Enabled = cameraOn;
        _btnChooseImage.Enabled = ready;
        _btnAddSample.Enabled = ready;
        _btnTrain.Enabled = ready;
    }

    private void SetBanner(string text, string htmlColor)
    {
        _banner.Text = text;
        _banner.BackColor = ColorTranslator.FromHtml(htmlColor);
    }

    private void SetStatus(string text) => _statusLabel.Text = text;

    private void ShowError(string message)
    {
        SetStatus(message.Replace(Environment.NewLine, " "));
        MessageBox.Show(this, message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void ShowWarning(string message)
    {
        MessageBox.Show(this, message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
