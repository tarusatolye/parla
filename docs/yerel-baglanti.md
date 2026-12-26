# Yerel bağlantı (Windows)

Parla açıkken aynı bilgisayardaki programlar (örneğin tMasa) parlaklığı okuyabilir ve değiştirebilir. Bağlantı ağa açılmaz. Dili tMonitor'ünküyle aynıdır, yalnız boru adı farklıdır.

- Ad: `\\.\pipe\parla-<Windows oturum numarası>`
- Bağlantı başına bir istek ve bir yanıt. İkisi de UTF-8, tek satır JSON; satır `\n` ile biter. İstek en çok 4096 bayt.
- Parla kapalıysa boru yoktur, bağlanma hemen «bulunamadı» ile biter.
- Bağlanan program kendi süresini koymalı ve borunun sahibinin kendi kullanıcısı olduğunu denetlemelidir.
- Giriş kaynağı ve ayarlar bu yoldan değişmez.

Durum:

```json
{"surum":1,"islem":"durum"}
{"surum":1,"ekranlar":[{"kimlik":"…","ad":"…","dahili":false,"parlaklik":40}]}
```

Parlaklık (0-100). `kimlik` verilmezse bütün ekranlar değişir. Ekrana yazma arka planda biter, yanıt onu beklemez. Yazılımla karartılan ekranda Parla en az %15 uygular; gerçek değer `durum` ile okunur:

```json
{"surum":1,"islem":"parlaklik","kimlik":"…","parlaklik":60}
{"surum":1}
```

Pencereyi açma:

```json
{"surum":1,"islem":"goster"}
{"surum":1}
```

Hata yanıtı: `{"surum":1,"hata":"istek"}`. Değerler: `istek` (bozuk, yarım ya da sınırı aşan istek), `surum`, `islem`, `kimlik` (böyle bir ekran yok ya da Parla'da kapalı), `uygulanamadi` (pencere meşgul).
