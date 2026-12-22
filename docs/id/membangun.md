# Membangun, menguji, mengemas

[English](../en/building.md) · [Kembali ke README](../../README.id.md)

## Yang diperlukan

| | Untuk |
|---|---|
| .NET 10 SDK (`global.json` meminta 10.0.4xx) | semuanya |
| `dotnet workload install android`, JDK 21, Android SDK | hanya Android |
| Blender 5 | hanya untuk membangun ulang model |

Mesin 3D-nya, [Three.Net](https://www.nuget.org/packages/ThreeNet), diambil dari NuGet beserta inti native untuk setiap sistem.

## Desktop

```bash
dotnet build src/IndoWildWater.Desktop -c Release
dotnet run --project src/IndoWildWater.Desktop -c Release
```

Opsi program untuk pengembangan:

| Opsi | |
|---|---|
| `--play uluwatu:FreeSurf:shortboard` | langsung ke air: arena, mode, wahana |
| `--bench 10` | bersama `--play`: mengukur sepuluh detik di jendela asli, mencetak satu baris, lalu keluar |
| `--profile folder` | menyimpan kemajuan dan pengaturan di tempat lain |

## Installer

`.github/workflows/release.yml` membangun installer Windows, Linux, dan macOS di mesin aslinya, menjalankan pengujian aturan,
menyalakan gim yang sudah terpasang di Linux dan macOS, dan untuk sebuah tag memasukkan semuanya ke draf rilis:

```bash
git tag v0.1.0 && git push origin v0.1.0
```

Dengan tangan, di sistem yang bersangkutan, memakai versi dari `Directory.Build.props`:

```bash
dotnet publish src/IndoWildWater.Desktop -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -o dist/app
ISCC /DVersion=0.1.0 /DSource=%CD%\dist\app /DOutput=%CD%\dist\out packaging\windows\setup.iss   # Windows, Inno Setup 6
packaging/linux/build.sh 0.1.0 dist/app dist/out                                                    # .deb dan AppImage, dengan -r linux-x64
packaging/macos/build.sh 0.1.0 arm64 dist/app dist/out                                              # .dmg, dengan -r osx-arm64
```

## Android

```bash
dotnet publish src/IndoWildWater.Android -c Release
adb install -r src/IndoWildWater.Android/bin/Release/net10.0-android/com.syubadubin.indowildwater-Signed.apk
```

Paket itu memakai kunci debug komputermu. Rilis ditandatangani dengan kunci studio, yang tidak ada di repositori ini; tanpa
kunci itu pembaruan tidak bisa menggantikan gim yang sudah terpasang. Berkas sandinya dua baris: sandi penyimpanan kunci, lalu
sandi kuncinya:

```bash
dotnet publish src/IndoWildWater.Android -c Release -p:AndroidKeyStore=true -p:AndroidSigningKeyStore=<berkas> \
  -p:AndroidSigningKeyAlias=indowildwater -p:AndroidSigningStorePass=file:<berkas sandi> -p:AndroidSigningKeyPass=file:<berkas sandi>
```

Untuk mengukur sebuah perangkat, mulai permainan dari komputer dan baca hasilnya di log:

```bash
adb shell am start -n com.syubadubin.indowildwater/crc64bf0d906e375486f3.MainActivity --es play citarik:RiverRace:raft --ei bench 10
adb logcat -s IndoWildWater
```

## Mengubah mesin 3D

Untuk mencoba perubahan Three.Net sebelum dirilis, bangun inti native-nya dan arahkan gim ke salinan kerjamu:

```bash
cargo build --release --manifest-path <ThreeNet>/rust/threenet-core/Cargo.toml
dotnet run --project src/IndoWildWater.Desktop -c Release -p:ThreeNetRoot=<ThreeNet> -p:SkipRustBuild=true
```

Variabel `THREENET_ROOT` sama artinya dengan `-p:ThreeNetRoot`. Untuk Android, jalankan dulu
`cargo ndk -t arm64-v8a -t x86_64 --platform 26 build --release` di `rust/threenet-core`.

## Pengujian

```bash
dotnet test tests/IndoWildWater.Tests -c Release
dotnet test tests/IndoWildWater.Tests -c Release --filter "FullyQualifiedName~SurfTests"
dotnet test tests/IndoWildWater.Tests -c Release --filter "FullyQualifiedName~TheResolutionSettlesWhereTheDisplayIsMet"
```

Setiap suite berdiri sendiri dan boleh dijalankan bersamaan: `SurfTests`, `RiverTests`, `DataTests`, `GameLayerTests`,
`AudioTests`, `UiTests`. Lapisan gim digambar di luar layar, jadi pengujian itu memerlukan adaptor grafis.

## Gambar

Dua alat mengambil semua gambar di dokumentasi ini, sehingga bisa diambil ulang setelah ada perubahan:

```bash
# airnya: arena, saat, kamera, cuaca, dan kualitas apa pun
dotnet run --project tools/IndoWildWater.Shots -c Release -- out=shots arena=uluwatu at=18 camera=Chase quality=High size=1600x900
dotnet run --project tools/IndoWildWater.Shots -c Release -- out=shots arena=citarik at=33 camera=Cinematic cut=3

# layar-layarnya
dotnet run --project tools/IndoWildWater.Screens -c Release -- out=screens only=title,arena lang=id size=1360x800

# unggahan media sosial, dari docs/marketing/art dan docs/marketing/screenshots
python tools/marketing/build_posts.py
```
