# Parla

Windows 10/11 için harici ve dahili ekranların **Parlaklık (Brightness)**, **Kontrast (Contrast)** ve **Renk Sıcaklığı (Temperature / Kelvin)** seviyelerini sistem tepsisinden anında kontrol eden hafif, native C# / WPF masaüstü uygulaması.

## Özellikler
- **Donanımsal DDC/CI Kontrolü (`dxva2.dll`)**: Harici monitörlerin gerçek donanım parlaklığını ve kontrastını doğrudan ayarlar (yüksek seviye DDC/CI + düşük seviye VCP `0x10`/`0x12` desteği).
- **Dahili Ekran Desteği (WMI)**: Dizüstü bilgisayar ekranlarının parlaklığını Windows WMI üzerinden kontrol eder.
- **Yazılımsal Yedekleme (Gamma Ramp + Tıklama Geçirgen Karartma Katmanı)**: DDC/CI desteklemeyen veya kapalı olan harici ekranlarda da kesintisiz parlaklık ve kontrast kontrolü sağlar.
- **Aktif Renk Sıcaklığı (2.700 K – 9.300 K)**: Sıcak kehribardan nötr 6.500 K ve soğuk maviye kadar gerçek zamanlı renk sıcaklığı ayarı.
- **Modlar, Özelleştirme ve Tema**: 10 farklı Tarus teması, üst çubuk filtreleme (Ekran/Parlaklık/Kontrast/Sıcaklık/Modlar), masaüstü kompakt OSD bildirimi ve Windows ekran değişimlerinde kayıtlı seviyeleri otomatik uygulama.
- **Global Klavye Kısayolları & Otomasyon**:
  - Parlaklık artırma/azaltma, modlar arasında döngü (`CycleModes`), yüzde ayarlama (`SetBrightnessPercent`) ve yerel CLI komutları.
- **Çift Dil Desteği**: Ayarlar'dan anında **Türkçe** ve **English** arasında geçiş yapılabilir.

## Derleme ve Çalıştırma
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\dist\Parla.exe
```

## Ekran Tanılama (Opsiyonel)
Bağlı monitörleri ve algılanan kontrol modlarını (DDC/CI, WMI, Yazılım) görmek için:
```powershell
.\dist\Parla.exe --probe | Out-String
```
