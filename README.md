<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/afis-koyu.svg">
  <source media="(prefers-color-scheme: light)" srcset="docs/readme/afis-acik.svg">
  <img alt="Parla — Windows" src="docs/readme/afis-koyu.svg" width="100%">
</picture>

<p align="center">
  <a href="LICENSE"><img alt="Lisans: MIT" src="https://img.shields.io/badge/lisans-MIT-c8b89a?style=flat-square&labelColor=0c0b0a"></a>
  <img alt="Platform: Windows" src="https://img.shields.io/badge/platform-Windows-c8b89a?style=flat-square&labelColor=0c0b0a">
  <a href="https://github.com/tarusatolye/parla/releases/latest"><img alt="Son sürüm" src="https://img.shields.io/github/v/release/tarusatolye/parla?style=flat-square&color=c8b89a&labelColor=0c0b0a&label=s%C3%BCr%C3%BCm"></a>
</p>

<p align="center"><b>Türkçe</b> · <a href="README.en.md">English</a></p>

**Parla**, Windows 10/11 için harici ve dahili ekranların **Parlaklık**, **Kontrast**, **Renk Sıcaklığı (Kelvin)** ve **Monitör Giriş Kaynağı (HDMI / DisplayPort / USB-C)** ayarlarını sistem tepsisinden anında yöneten hafif, native C# / WPF masaüstü uygulamasıdır.

### ◢ Ekran Görüntüleri

| Tarus Görünümü | Windows Görünümü |
|---|---|
| ![Parla Tarus Görünümü](docs/screenshots/parla-flyout.png) | ![Parla Windows Görünümü](docs/screenshots/parla-windows.png) |

![Parla Ayarlar Penceresi](docs/screenshots/parla-settings.png)

### ◢ Ne yapar

- **Donanımsal DDC/CI Kontrolü (`dxva2.dll`)**: Harici monitörlerin gerçek donanım parlaklığını (VCP `0x10`) ve desteklenen giriş kaynaklarını (VCP `0x60`) doğrudan kontrol eder.
- **Monitör Giriş Kaynağı (Cihaz) Değiştirici**: Aynı monitöre bağlı cihazlar (`HDMI 1`, `HDMI 2`, `DisplayPort 1`, `USB-C`) arasında tek tıkla veya kısayolla geçiş yapın; portlara özel cihaz adları (`PS5`, `İş PC`) verin ve istemediğiniz portları gizleyin.
- **Dahili Ekran Desteği (WMI) & Yazılımsal Yedekleme**: Dizüstü bilgisayar panellerini WMI üzerinden, DDC/CI olmayan ekranları ise Gamma Ramp + karartma katmanı ile kontrol eder.
- **Aktif Renk Sıcaklığı (2.700 K – 9.300 K)**: Sıcak kehribardan nötr `6.500 K` ve soğuk mavi tonlara anlık geçiş.
- **İki Pencere Stili (Tarus / Windows)**: İster Tarus tepsi kartı görünümünü ister Windows yerel stilini kullanın.
- **Modlar, Zamanlamalar, Uygulama Kuralları & Tetikleyiciler**: Saate göre otomatik parlaklık/sıcaklık, etkin uygulamaya göre profil ve boşta/kilit/pil tetikleyicileri.
- **Kapsamlı Global Kısayollar**:
  - Parlaklık, kontrast, sıcaklık ve yüzde ayarlama
  - `Modlar arası geçiş`, `Ekranlar arası geçiş`
  - `Cihazlar arası geçiş` (giriş döndürme), `Belirli cihaza geçiş` (aynı monitörde her cihaza ayrı kısayol) ve `Önceki cihaza geçiş`
- **Taşınabilir (`portable.flag`) Modu**: `Parla.exe` yanında `portable.flag` varsa tüm ayarlar `.exe` yanındaki `data` klasöründe saklanır.
- **Çift Dil ve Tema**: 9 Tarus teması (Sistem dahil), özel vurgu rengi ve anında **Türkçe / English** dil desteği.
- **Yerel Bağlantı**: Uygulama açıkken aynı bilgisayardaki programlar da parlaklığı okuyup değiştirebilir: [yerel bağlantı](docs/yerel-baglanti.md).

### ◢ Kurulum

[**Son sürümü indir →**](https://github.com/tarusatolye/parla/releases/latest)

- **Windows 10/11:** `Parla.exe` dosyasını indirip çalıştırın. İmzasız sürümde SmartScreen uyarı verirse *Ek bilgi → Yine de çalıştır*ı seçin.

### ◢ Kaynaktan derleme

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\dist\Parla.exe --probe
.\dist\Parla.exe --self-test
```

### ◢ Lisans ve atıf

- Kullanım koşulları ve sorumluluk reddi: [KULLANIM-SOZLESMESI.md](KULLANIM-SOZLESMESI.md)
- Açık kaynak lisansı: [LICENSE](LICENSE)

<p align="center"><sub><a href="https://tarus.tr">tarus.tr</a> · <a href="mailto:bilgi@tarus.tr">bilgi@tarus.tr</a> · PAFTA 11 · IŞIK · ÇARŞAMBA, SAMSUN</sub></p>
