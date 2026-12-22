# Model, tekstur, dan gambar

[English](../en/assets.md) · [Kembali ke README](../../README.id.md)

Semua yang ditampilkan gim ini bisa dibuat ulang dari skrip dan beberapa gambar sumber.

## Model

Sekitar seratus model, dibangun oleh skrip Python yang dijalankan di dalam Blender 5:

| Skrip | Membuat |
|---|---|
| `tools/blender/build_characters.py`, `iww_skins.py` | tokoh pria dan wanita, masing-masing versi penuh dan ringan, dengan satu kerangka |
| `tools/blender/build_animals.py` | buaya, orang utan, hiu, pari manta |
| `tools/blender/build_craft.py` | papan, perahu karet, kayak, kano, dayung |
| `tools/blender/build_props.py` | pohon, batu, rumah, perahu, satwa lainnya, sampah |
| `tools/blender/iww_common.py` | bagian bersama: palet, bentuk, bayangan, ekspor |

Mulailah dari berkas kosong: **skrip ini mengosongkan scene yang sedang terbuka.** Di konsol Python Blender:

```python
import sys; sys.path.insert(0, r"<repositori ini>\tools\blender")
import iww_common, build_props
build_props.build(r"<repositori ini>\assets\models")
```

**Tokoh dan keempat satwa itu berawal dari pahatan** yang dibuat Rodin dari sebuah deskripsi (`tools/blender/generated`).
Skripnya menyederhanakan pahatan itu menjadi beberapa ribu segitiga, membuang bagian yang tertutup baju, memberi tokoh
kerangka, tangan, dan perlengkapan, lalu menulis kulitnya ke `assets/textures/person_*.png` dan `animal_*.png`.
`person_*_mask.png` menandai kain yang bisa dicelup, sehingga pemain tetap bisa memilih warnanya.

**Satu material untuk semua yang lain.** Koordinat gambar pada verteks tidak dipakai seperti biasanya. `u` memilih kolom palet dan
`v` adalah bayangan yang sudah dihitung di titik itu. Gim membuat tekstur palet dari `assets/models/palette.json`, sehingga
pelampung atau lambung bisa ganti warna dengan mengubah satu kolom. Kalau menambah warna, ekspor model yang memakainya *dan*
`palette.json`.

**Daun berupa kartu** yang dipotong dari `leaves.png`; untuk kartu ini `u` dan `v` juga membawa nomor gambar dan ketinggian
di tanaman, yang diperlukan angin.

**Karakter berdiri dalam pose T** dan tidak punya klip animasi. Gim yang mengatur posenya; lihat
[arsitektur.md](arsitektur.md).

![Memilih karakter](../images/character.jpg)

## Tekstur

```bash
python tools/textures/build_textures.py    # memerlukan Pillow, numpy, scipy
```

| Hasil | Isinya |
|---|---|
| `foam.png` | berapa lama buih bertahan di setiap titik; berulang tanpa sambungan |
| `splash.png` | enam belas cipratan: ledakan, kipas, kabut |
| `leaves.png` | empat rumpun: lebar, kecil, pakis, sulur |
| `person_*.png`, `animal_*.png` | kulit, ditulis oleh skrip Blender di atas |

Riak halus dan pola cahaya di dasar air berasal dari `WaterDetail` di Three.Net, dihitung saat gim dinyalakan.

## Gambar

`assets/art` berisi gambar judul, papan jalan dan muka toko, ikon, dan satu kartu untuk setiap arena. Kartu arena adalah
tangkapan layar asli dari `tools/IndoWildWater.Shots` berukuran 1200x560; ambil ulang kalau tampilannya berubah.

`docs/reference` berisi gambar buatan AI yang menjadi acuan untuk laut, sungai, dan awak perahu. Itu bukan tangkapan layar
dan tidak dimuat oleh gim. `docs/marketing` berisi gambar untuk media sosial beserta keterangannya.

## Asal-usul

| | |
|---|---|
| Model | dibuat untuk gim ini, dengan skrip di Blender; tokoh, buaya, orang utan, hiu, dan pari manta berawal dari pahatan Rodin |
| Gambar judul, papan jalan, ikon, gambar acuan, sumber tekstur | dibuat dengan GPT Image lewat server MCP Rodin |
| Suara dan musik | dihitung oleh gim |
| Huruf | [Unbounded](https://fonts.google.com/specimen/Unbounded), [Plus Jakarta Sans](https://fonts.google.com/specimen/Plus+Jakarta+Sans), SIL Open Font License; lisensinya ada di sebelah hurufnya |
