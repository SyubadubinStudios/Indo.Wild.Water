# Progress · Catatan pengembangan

**Dibuat oleh Ariana Mischa Fadhila dan Raihanna Feyza Jasmine dari Syubadubin Studios**

What comes next is in [PLAN.md](PLAN.md). Rencana berikutnya ada di [PLAN.md](PLAN.md).

## 0.1.0 (2026-12-23)

### English

**Made**

- Core: 19 arenas, 13 modes, 17 craft with trade-off upgrades, surf and river physics in two handling styles, rivals,
  points and combos, four skill trees, story in six chapters, daily challenge, challenge codes, ghosts, replays.
- Game: sea and river stages, four times of day and five kinds of weather, animals, villages and boats, characters posed by
  inverse kinematics, sound and music synthesised at start-up, four quality levels.
- Interface: 13 screens, HUD, touch pad, gamepad, photo mode, Indonesian and English.
- Three.Net 0.14.1: open sea, breaking waves with a real barrel, rivers, wakes, water detail, baked sky, pipelined pixel
  readback, cheaper skinning, sound on Android. Released on NuGet, described in the `Progress.md` of that repository.
- Installers for Windows, macOS, Linux and Android; pictures and captions for social media in `docs/marketing`.
- Tools to take every picture in the documentation, and scripts for every model and texture.

**Checked** on Windows 11, Core i7-8650U, Intel UHD 620, 16 GB:

| | |
|---|---|
| Tests of the game | 147 passed |
| Tests of Three.Net | .NET 251 passed, Rust 174 passed, 1 marked as ignored |
| Pictures | every arena photographed and looked at |

Frames per second in the real window, 1366x768 screen, automatic resolution on. The last column is the part of full
resolution it settled at.

| Level | Arena | Frames/s | Late frames | Scale |
|---|---|---:|---:|---:|
| Low | Uluwatu | 61.8 | 0% | 0.61 |
| Low | Citarik | 61.6 | 0% | 0.61 |
| Low | Mamberamo | 61.2 | 0% | 0.61 |
| Medium | Uluwatu | 61.6 | 1% | 0.74 |
| Medium | Citarik | 51.8 | 18% | 0.54 |
| Medium | Mamberamo | 57.3 | 8% | 0.54 |
| High | Uluwatu | 33.3 | 81% | 0.87 |
| High | Citarik | 19.2 | 100% | 0.87 |
| High | Mamberamo | 18.3 | 100% | 0.87 |

On a Huawei MatePad SE 11 (Kirin 710, Mali-G51, Android 10), quality Low, at a fixed 0.27 of full
resolution:

| Arena | Frames/s |
|---|---:|
| Uluwatu | 20 |
| Citarik | 6 |

**Not checked, or not good enough yet**

- High and Ultra do not reach 60 frames per second on this chip, and no faster one was available.
- Android installs, starts, draws and opens its sound, but is too slow on that tablet to play well. No fast phone was
  available.
- macOS and Linux: the release workflow installs the package and lets the game play itself. On GitHub's virtual Macs it ran
  at 45 to 57 (Apple silicon) and 26 to 38 (Intel build) frames per second, quality Medium. GitHub's Linux machine has no
  graphics chip; there the picture is right, but drawn by the processor at 6 to 10 frames per second, quality Low. Nobody has
  played on a real Mac or Linux machine yet.
- Nobody has listened to the sound; tests measure loudness, clipping and seams only.
- Nobody but scripted riders has played whole runs.
- No online play.

### Bahasa Indonesia

**Dibuat**

- Core: 19 arena, 13 mode, 17 wahana dengan modifikasi yang memberi dan mengambil, fisika ombak dan sungai dalam dua gaya
  kendali, lawan, poin dan combo, empat pohon keahlian, cerita enam bab, tantangan harian, kode tantangan, bayangan,
  tayang ulang.
- Game: panggung laut dan sungai, empat waktu dan lima cuaca, satwa, kampung, dan perahu, karakter yang posenya dihitung dengan
  kinematika terbalik, suara dan musik yang disintesis saat dinyalakan, empat tingkat kualitas.
- Antarmuka: 13 layar, HUD, kendali sentuh, gamepad, mode foto, bahasa Indonesia dan Inggris.
- Three.Net 0.14.1: laut terbuka, ombak pecah dengan barrel sungguhan, sungai, jejak perahu, rincian air, langit yang
  dipanggang, pembacaan piksel bertahap, skinning yang lebih murah, suara di Android. Sudah dirilis di NuGet, dijelaskan di
  `Progress.md` repositori itu.
- Installer untuk Windows, macOS, Linux, dan Android; gambar dan keterangan untuk media sosial di `docs/marketing`.
- Alat untuk mengambil semua gambar di dokumentasi, dan skrip untuk semua model dan tekstur.

**Diperiksa** di Windows 11, Core i7-8650U, Intel UHD 620, 16 GB:

| | |
|---|---|
| Pengujian gim | 147 lulus |
| Pengujian Three.Net | .NET 251 lulus, Rust 174 lulus, 1 ditandai dilewati |
| Gambar | setiap arena difoto dan dilihat |

Kecepatannya ada di tabel bagian bahasa Inggris: kualitas Rendah mencapai 60 frame per detik di ketiga arena yang diukur;
Sedang mencapainya di Uluwatu, 51,8 di Citarik, dan 57,3 di Mamberamo; Tinggi hanya 18 sampai 33. Di tablet Huawei MatePad SE 11
(Kirin 710, Mali-G51) kualitas Rendah berjalan 20 frame per detik di Uluwatu dan 6 di Citarik.

**Belum diperiksa, atau belum cukup baik**

- Tinggi dan Ultra tidak mencapai 60 frame per detik di chip ini, dan tidak ada yang lebih cepat untuk mencobanya.
- Di Android gim terpasang, menyala, tergambar, dan membuka suaranya, tetapi terlalu lambat di tablet itu untuk dinikmati. Tidak ada
  ponsel kencang untuk mencobanya.
- macOS dan Linux: alur rilis memasang paketnya lalu membiarkan gim bermain sendiri. Di Mac virtual GitHub gim berjalan 45
  sampai 57 (Apple silicon) dan 26 sampai 38 (versi Intel) frame per detik, kualitas Sedang. Mesin Linux GitHub tidak punya chip
  grafis; gambarnya benar, tetapi digambar oleh prosesor, 6 sampai 10 frame per detik, kualitas Rendah. Belum ada yang memainkannya
  di Mac atau mesin Linux sungguhan.
- Suaranya belum didengarkan siapa pun; pengujian hanya mengukur kekerasan, clipping, dan sambungan.
- Selain pemain buatan, belum ada yang memainkannya dari awal sampai akhir.
- Belum ada permainan daring.
