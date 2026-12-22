# Indo Wild Water

[English](README.md) · **Bahasa Indonesia**

*Taklukkan ombaknya. Baca arusnya. Pulang bawa cerita.*

Gim 3D selancar, arung jeram, dan kayak keliling Indonesia: barrel Uluwatu, jeram Asahan, perairan buaya di Mamberamo,
sampai balap kayak di kanal Jakarta rekaan. Ditulis dalam C# di atas .NET 10 dengan
[Avalonia UI](https://avaloniaui.net) dan mesin 3D Three.Net.

[![Indo Wild Water](docs/marketing/banner.jpg)](https://github.com/SyubadubinStudios/Indo.Wild.Water/releases/latest)

Semua gambar di bawah ini adalah gimnya sendiri:

![Di dalam barrel Uluwatu](docs/images/barrel.jpg)

| | |
|---|---|
| ![Perahu karet di jeram Citarik](docs/images/citarik.jpg) | ![Hujan di ngarai Asahan](docs/images/asahan.jpg) |
| ![Senja di Kuta](docs/images/kuta.jpg) | ![Ombak raksasa di mode fantasi](docs/images/megawave.jpg) |
| ![Orang utan mengamati dari batang kayu di rawa Kapuas](docs/images/orangutan.jpg) | ![Buaya muara di Mamberamo](docs/images/crocodile.jpg) |

## Isinya

- **19 arena**: enam tempat selancar, enam sungai dan rawa, lima perairan kota, dua danau. Arena kota, banjir, dan
  tsunami adalah tempat rekaan dan ditandai demikian.
- **13 mode**: selancar bebas, kejuaraan, adu trik, balapan, lawan waktu, penyelamatan, sungai bersih, ekspedisi, kejar
  banjir, evakuasi tsunami, dan ombak raksasa arcade. Di sini tsunami adalah sesuatu yang harus dijauhi, tidak pernah
  untuk diselancari.
- **17 wahana**, dari shortboard dan perahu karet sampai kano tradisional dan ban dalam. Setiap modifikasi memberi dan
  mengambil.
- **Dua gaya kendali**: Arcade, dan Simulasi yang menyerahkan keseimbangan dan ketepatan waktu kepadamu.
- **Kehidupan di sekitar air**: hiu, pari manta, lumba-lumba, penyu, buaya, orang utan, rangkong, perahu nelayan,
  jetski, kano, dan rakit bambu. Warga kampung di tepi sungai menyambutmu, memperbaiki perahumu, dan melepasmu pergi.
- **Karakter pria dan wanita** yang setara di semua angka, berlengan batik megamendung, dengan pilihan kulit, rambut,
  dan hijab sport.
- **Cerita**, tantangan harian, kode tantangan untuk dibagikan, bayangan rekor, tayang ulang, dan mode foto.
- **Musik dan suara disintesis gim ini sendiri** saat dijalankan, dengan tema untuk tiap daerah.
- Bahasa Indonesia dan Inggris. Keyboard, gamepad, dan layar sentuh.

## Unduh

Gratis untuk semua sistem, dari **[rilis terbaru](https://github.com/SyubadubinStudios/Indo.Wild.Water/releases/latest)**:

| Sistem | Berkas | Lalu |
|---|---|---|
| Windows 10 atau 11, 64 bit | `…-windows-x64-setup.exe` | Jalankan. Tidak perlu administrator. Kalau SmartScreen menahan: *Info selengkapnya*, *Tetap jalankan* |
| macOS 14 ke atas | `…-macos-arm64.dmg` (Apple silicon), `…-macos-x64.dmg` (Intel) | Seret gim ke Applications. Saat pertama kali: *System Settings, Privacy & Security, Open Anyway* |
| Ubuntu 24.04, Debian 13 ke atas | `…-linux-x64.deb` | `sudo apt install ./IndoWildWater-*.deb` |
| Linux lain | `…-linux-x64.AppImage` | Beri izin dengan `chmod +x`, lalu jalankan. Perlu glibc 2.39 (Fedora 40, Mint 22) dan driver Vulkan |
| Android 8 ke atas | `…-android.apk` | Buka dan izinkan pemasangannya |

Peringatan itu muncul karena paketnya tidak ditandatangani dengan sertifikat berbayar dan tidak berasal dari toko aplikasi.
Laptop lama cukup untuk kualitas *Rendah*. Di Android, gim ini memerlukan ponsel baru yang kencang: di tablet dengan
Kirin 710, chip tahun 2018, gimnya berjalan tetapi terlalu lambat untuk dinikmati. Apa yang sudah dicoba di mesin apa tertulis di
[Progress.md](Progress.md).

## Menjalankan dari kode sumber

Cukup [.NET 10 SDK](https://dotnet.microsoft.com/download). Mesin 3D-nya diambil dari NuGet.

```bash
dotnet run --project src/IndoWildWater.Desktop -c Release
```

## Kendali

| | Keyboard | Gamepad |
|---|---|---|
| Belok | A D atau ← → | Stik kiri |
| Dayung, pompa / rem | W S atau ↑ ↓ | Trigger |
| Berdiri, meloncat, lempar tali | Spasi | A |
| Jongkok, tahan guncangan, eskimo roll | Shift | B atau LB |
| Condongkan badan, salto di udara | Q E | Stik kanan |
| Boost adrenalin | F | X atau RB |
| Kamera, mode foto, jeda | C, P, Esc | Y, Select, Start |

## Dokumentasi

| | Bahasa Indonesia | English |
|---|---|---|
| Cara bermain | [bermain.md](docs/id/bermain.md) | [playing.md](docs/en/playing.md) |
| Membangun, menguji, mengemas | [membangun.md](docs/id/membangun.md) | [building.md](docs/en/building.md) |
| Susunan kode | [arsitektur.md](docs/id/arsitektur.md) | [architecture.md](docs/en/architecture.md) |
| Model, tekstur, gambar | [aset.md](docs/id/aset.md) | [assets.md](docs/en/assets.md) |
| Gambar untuk media sosial | [marketing](docs/marketing/README.md) | [marketing](docs/marketing/README.md) |

[PLAN.md](PLAN.md) berisi rencana berikutnya, [Progress.md](Progress.md) berisi apa yang sudah dikerjakan dan sejauh mana
sudah diperiksa.

## Kredit

**Dibuat oleh Ariana Mischa Fadhila dan Raihanna Feyza Jasmine dari Syubadubin Studios**

Mesin 3D: [Three.Net](https://github.com/DotNetVibeCoderz/Vibe_Graphics/tree/main/ThreeNet). Antarmuka: Avalonia UI. Model:
Blender, dengan tokoh dan empat satwa yang dipahat oleh Rodin. Ilustrasi dan sumber tekstur: GPT Image. Huruf: Unbounded dan
Plus Jakarta Sans. Lisensi: [MIT](LICENSE).

Jangan meniru aksi di gim ini. Pakailah pelampung dan pergilah dengan pemandu.
