# YMH219-FaceRecognition

Nesne Tabanlı Programlama (YMH 219) – OpenCV ile Yüz Algılama ve Tanıma.

Windows Forms (C# / .NET 10) ve **OpenCvSharp** ile geliştirilmiş masaüstü uygulaması: kameradan veya görüntü dosyasından yüzleri bulur, dikdörtgenle işaretler ve kullanıcının oluşturduğu **küçük yerel örnek kümesi** üzerinde etiket + güven değeri gösterir.

> **Kapsam ve gizlilik:** Uygulama yalnızca ders kapsamında, yerel ve gönüllü örneklerle kullanılmalıdır. Hiçbir görüntü ağa gönderilmez; örnekler yalnızca kullanıcının kendi bilgisayarında saklanır.

## Kullanılan Teknolojiler / NuGet Paketleri

| Paket / Teknoloji | Açıklama |
|---|---|
| C# / .NET 10 (`net10.0-windows`) | Dil ve çalışma zamanı |
| Windows Forms | Arayüz (`PictureBox`, `Timer`, ...) |
| `OpenCvSharp4` 4.x | OpenCV C# sarmalayıcısı (`VideoCapture`, `CascadeClassifier`, `LBPHFaceRecognizer`) |
| `OpenCvSharp4.runtime.win` 4.x | Windows yerel OpenCV kütüphaneleri (contrib/face modülü dahil) |
| `OpenCvSharp4.Extensions` 4.x | `Mat` → `Bitmap` dönüşümü |
| Haar Cascade (`haarcascade_frontalface_default.xml`) | OpenCV deposundan alınan hazır yüz algılama modeli (`Assets/` klasöründe) |

**Yöntem:** Yüz algılama için **Haar Cascade**, tanıma için **LBPH (Local Binary Patterns Histograms)** algoritması kullanılır.

## Kurulum ve Çalıştırma

Gereksinimler: **Windows 10/11 (x64)**, **.NET 10 SDK**, (isteğe bağlı) Visual Studio 2026, bir web kamerası (kamera yoksa dosyadan görüntü seçilebilir) ve **Microsoft Visual C++ Redistributable (x64)**.

**Visual Studio ile:** `YMH219-FaceRecognition.sln` dosyasını açın ve `F5`'e basın (NuGet paketleri otomatik yüklenir).

**Komut satırı ile:**

```powershell
git clone https://github.com/<kullanici-adi>/YMH219-FaceRecognition.git
cd YMH219-FaceRecognition
dotnet run
```

### Kullanım adımları
1. **Kamera Başlat** (veya **Görüntü Seç…**): yüzler dikdörtgenle işaretlenir.
2. **Etiket / kişi adı** yazıp kamerada o kişi görünürken **Örnek Ekle**'ye basın. Her kişi için farklı açı ve ifadelerle 10–20 örnek ekleyin. **En az iki kişi (etiket)** gerekir; alternatif olarak kendi yüzünüzün iki farklı örnek kümesini (ör. "Ben-gözlüklü", "Ben-gözlüksüz") kullanabilirsiniz.
3. **Modeli Eğit**'e basın.
4. Artık algılanan yüzün üstünde **etiket** ve **güven %** görünür; sağdaki "Tanıma sonucu" kutusu da aynı bilgiyi listeler. Eşik değerinden uzak yüzler **Bilinmiyor** olarak işaretlenir.

Örnek yüzler `Belgeler\YMH219-FaceRecognition\Dataset\<etiket>\` klasöründe saklanır (**Veri Klasörünü Aç** düğmesiyle açılır) ve GitHub'a **yüklenmez**. Uygulama yeniden açıldığında mevcut örneklerle model otomatik eğitilir.

## Temel Özellikler

- Kamera görüntüsü veya seçilen resim arayüzde gösterilir (**Kamera Başlat / Durdur**, **Görüntü Seç**).
- Algılanan her yüz dikdörtgenle işaretlenir; **birden fazla yüz aynı karede** işaretlenip tanınabilir.
- İki veya daha fazla etiketle **LBPH tanıma**; etiket ve güven skoru hem görüntü üzerinde hem sonuç kutusunda gösterilir.
- **Basit eğitim/veri ekleme ekranı**: etiket yazıp kameradan veya seçilen görüntüden yüz örneği ekleme.
- Ayarlanabilir **eşik (mesafe)** değeri; güven % = 100 − LBPH mesafesi.
- Kamera bulunamadığında/kullanımda olduğunda, model dosyası eksik olduğunda, yüz bulunamadığında veya OpenCV kütüphaneleri yüklenemediğinde uygulama kapanmadan anlaşılır hata mesajı verir.

## Proje Yapısı

```
FaceRecognitionApp.csproj
Program.cs                         Giriş noktası
MainForm.cs                        Arayüz, olaylar, çizim
Assets/haarcascade_frontalface_default.xml
Models/FaceResult.cs               Algılanan yüz + tanıma sonucu
Services/
  CameraService.cs                 VideoCapture sarmalayıcısı
  FaceDetector.cs                  Haar Cascade ile yüz bulma, yüz hazırlama
  FaceRecognizerService.cs         LBPH eğitim ve tahmin
  DatasetStore.cs                  Yerel örnek kümesi (klasör = etiket)
  ImageFile.cs                     Türkçe karakterli yollarda güvenli görüntü okuma/yazma
  FaceAppException.cs              Kullanıcıya gösterilebilir hata türü
```

## Ekran Görüntüleri


<img width="2380" height="1473" alt="Ekran Resmi 2026-11-28 23 05 23" src="https://github.com/user-attachments/assets/41373cf5-9547-43d7-8fe4-ca5938621690" />



<img width="2459" height="1451" alt="Ekran Resmi 2026-11-28 23 05 36" src="https://github.com/user-attachments/assets/54db3b77-eb7a-4d59-84bf-dd4308eb0f4b" />



## Bilinen Sınırlamalar / Geliştirme Notları

- Yalnızca **Windows x64** için hazırlanmıştır (`OpenCvSharp4.runtime.win`). ARM tabanlı Windows'ta x64 .NET SDK kurularak x64 emülasyonuyla çalıştırılmalıdır.
- LBPH küçük veri kümeleri için basit bir yöntemdir; ışık, açı ve ifade değişimlerinden etkilenir. Doğruluk için her kişi için çeşitli örnekler eklenmelidir.
- Haar Cascade yalnızca önden bakan yüzleri iyi algılar.
- Haar Cascade dosyası OpenCV projesinden alınmıştır (OpenCV lisansına tabidir).
- Olası geliştirmeler: algılanan yüzleri klasöre otomatik kaydetme, DNN tabanlı algılama/tanıma.

## Öğrenci Bilgileri

**Öğrenci:** Sıla Ağgül  
**Öğrenci No:** 250541020  
**Ders:** Nesne Tabanlı Programlama (YMH 219)
