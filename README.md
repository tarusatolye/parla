# Parla

🇹🇷 **Türkçe** | [🇬🇧 English](README.en.md)

[![Sürüm](https://img.shields.io/badge/s%C3%BCr%C3%BCm-0.2.0-2c7be5?style=flat-square)](https://github.com/tarusatolye/parla/releases/tag/0.2.0)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0f172a?style=flat-square)](#)
[![Lisans](https://img.shields.io/badge/lisans-MIT-16a34a?style=flat-square)](LICENSE)

**Parla**, Windows 10/11 için harici ve dahili ekranların **Parlaklık**, **Kontrast**, **Renk Sıcaklığı (Kelvin)** ve **Monitör Giriş Kaynağı (HDMI / DisplayPort / USB-C)** ayarlarını sistem tepsisinden anında yöneten hafif, native C# / WPF masaüstü uygulamasıdır.

## Ekran Görüntüleri

| Tarus Görünümü | Windows Görünümü |
|---|---|
| ![Parla Tarus Görünümü](docs/screenshots/parla-flyout.png) | ![Parla Windows Görünümü](docs/screenshots/parla-windows.png) |

![Parla Ayarlar Penceresi](docs/screenshots/parla-settings.png)

## Öne Çıkan Özellikler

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

## macOS

macOS 13+ için yerel Swift menü çubuğu sürümü `mac/` klasöründedir (Apple Silicon'da DDC/CI, yazılımsal renk sıcaklığı, modlar, zamanlamalar, uygulama kuralları, CLI).

```bash
./build-mac.sh
open dist-mac/Parla.app
dist-mac/Parla.app/Contents/MacOS/Parla --probe
```

## Derleme ve Doğrulama

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\dist\Parla.exe --probe
.\dist\Parla.exe --self-test
```

## Kullanım Sözleşmesi ve Lisans

- Kullanım koşulları ve sorumluluk reddi: [KULLANIM-SOZLESMESI.md](KULLANIM-SOZLESMESI.md)
- Açık kaynak lisansı: [LICENSE](LICENSE)
