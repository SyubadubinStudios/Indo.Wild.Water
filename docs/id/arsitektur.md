# Susunan kode

[English](../en/architecture.md) · [Kembali ke README](../../README.id.md)

```
IndoWildWater.Core      aturan: ombak, sungai, wahana, permainan, poin, kemajuan, teks. Tanpa grafis.
      ↑
IndoWildWater.Game      gambar dan suara: panggung, tokoh, shader, kamera, musik. Tanpa jendela.
      ↑
IndoWildWater.UI        layar, HUD, masukan, pengaturan (Avalonia).
      ↑
IndoWildWater.Desktop · IndoWildWater.Android      penyalaan, berkas, jendela. Setipis mungkin.
```

`tests/IndoWildWater.Tests` menguji tiga lapisan pertama. `tools/` berisi alat pemotret dan skrip Blender.

## Permainan adalah perhitungan

`Run` (di Core) maju dengan langkah tepat 1/60 detik dan hanya bergantung pada `RunSetup` (arena, mode, wahana, kendali,
benih acak) dan masukan pemain. Tidak ada jam, tidak ada sumber acak sendiri, tidak ada yang dibaca balik dari gambar.
Hasilnya tiga hal:

- **Tayang ulang** adalah daftar masukan yang dimainkan lagi. `GameSession.Replay` membuat permainan yang sama dan
  memberinya masukan itu.
- **Kode tantangan** adalah susunan yang dipadatkan. Kode yang sama menumbuhkan sungai yang sama di mana saja.
- **Pengujian** menaiki ombak dan mengarungi sungai tanpa menggambar apa pun.

Kalau menambah sesuatu, jagalah sifat ini: ambil keacakan dari benih, jangan dari `Random.Shared`, jam, atau lamanya frame.
`GameSession` yang mengubah frame layar menjadi langkah.

## Air yang sama untuk mata dan perahu

Wahana harus mengapung di permukaan yang terlihat, jadi setiap ombak didefinisikan sekali dan dihitung dua kali.

| | Didefinisikan oleh | Di CPU | Di GPU |
|---|---|---|---|
| Laut lepas | `OceanWaves` | `HeightAt`, dipakai wahana dan satwa | `OceanSurface` |
| Ombak pecah | `SurfBreak` + `BreakingWave` | profilnya, dipakai `SurfRider` | mesh yang melengkung, karena peta ketinggian tidak bisa menggantung |
| Sungai | `RiverCourse` | dasar, muka air, dan arus, dipakai `RiverCraft` | `FlowSurface`, menerima lintasan sebagai tekstur |
| Riak dan jejak perahu | `WaterInteraction` | dicap oleh panggung | tekstur float yang ditambahkan oleh shader |

`OceanWaves`, `OceanSurface`, `BreakingWave`, `FlowSurface`, `WaterInteraction`, `WaterDetail`, dan `SkyBaker` ditulis untuk
gim ini tetapi tinggal di Three.Net, karena gim air mana pun bisa memakainya. Penjelasannya ada di `docs/effects.md` milik
pustaka itu. Pengujiannya membandingkan ketinggian dari C# dengan permukaan yang tergambar; jalankan setelah mengubah
salah satunya.

![Ombak dari atas](../images/uluwatu-drone.jpg)

## Panggung

`Stage` mengubah permainan menjadi adegan. `SurfStage` dan `RiverStage` membangunnya di utas latar, lalu menggerakkan isinya
setiap frame. Keduanya membaca permainan dan tidak pernah mengubahnya. Yang dipakai bersama: `Atmosphere` (cahaya, udara, dan
warna air dari waktu dan cuaca), `Spray` (semua partikel), `ModelLibrary`, `CameraRig`.

Satu hutan hanya beberapa perintah gambar: semua benda memakai satu material, mengambil warna dari satu tekstur palet, dan
digambar sebagai instance, dalam kelompok yang bisa dilewati ketika berada di belakang kamera.

Karakter tidak memakai animasi rekaman. `Pose` menentukan letak pinggul, tangan, dan kaki, lalu `Rig` menghitung
persendiannya. Karena itu pose yang sama cocok untuk semua tubuh, tangan tetap memegang dayung, dan kaki tetap menempel di
papan yang miring.

## Suara

`Synth`, `SoundBank`, dan `Music` menghitung semua suara saat gim dinyalakan, di utas pekerja. Tidak ada berkas audio.
Musiknya tiga versi dari satu lagu, dicampur langsung seiring permainan memanas.

## Layar

`Shell` memegang tampilan 3D, sesi yang berjalan, dan tumpukan `Screen`. Simulasi, gambar, dan antarmuka berjalan di utas UI;
pembangunan panggung, musik, dan penyimpanan tidak. `Pilot` menggabungkan keyboard, gamepad, dan sentuhan menjadi satu
`PlayerInput`. Teks berasal dari `Strings.cs`, kedua bahasa berdampingan.

## Kecepatan

- `Quality` memuat semua angka yang memakan waktu, untuk empat tingkat kualitas.
- `Pace` menurunkan resolusi ketika frame terlambat dan menaikkannya lagi dengan hati-hati. Kalau piksel yang lebih sedikit
  tidak menolong, ia berhenti mencoba, sebab berarti bukan kartu grafis yang lambat.
- Air yang rinci hanya ada di sekitar kamera. Air yang jauh memakai lebih sedikit gelombang dan mesh yang lebih kasar.
- Perahu dan satwa yang jauh dari pemain disembunyikan dan tidak dianimasikan. Lawan dan awak memakai model yang lebih ringan.
- Frame yang tenang seharusnya tidak mengalokasikan memori. Pakai ulang buffer di semua yang dipanggil dari `Update`.

Ukurlah di jendela asli, dengan build jadi:

```bash
IndoWildWater.Desktop --play citarik:RiverRace:raft --bench 12
```

## Menambah sesuatu

| | |
|---|---|
| Arena | satu entri di `ArenaCatalog.cs`, satu gambar di `assets/art/arenas/<id>.jpg`. `DataTests` memeriksanya. |
| Wahana | satu entri di `CraftCatalog.cs`, satu model dari `tools/blender/build_craft.py` |
| Modifikasi | `CraftCatalog.cs`. Jumlah perubahannya harus nol; ada pengujian yang menjaganya. |
| Teks | `Strings.cs`, kedua bahasa |
| Trik | `TrickBook`, dan bagian di `SurfRider` atau `RiverCraft` yang mengenalinya |
