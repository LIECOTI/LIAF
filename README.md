# LIAF

Open-source Windows desktop utility built with **C# .NET 10 + WinUI 3** for Android device management, flashing, and firmware downloads.

## Features
- **Home Dashboard**: Device info table (brand, model, codename, Android version, bootloader status, A/B slot, platform, CPU arch, resolution, density, kernel), live battery/storage/RAM stats, and mode-aware reboot buttons (`adb reboot` in Android/Recovery/Sideload, `fastboot reboot` in Fastboot/Fastbootd).
- **App Manager**: List user/system packages, filter, launch, force stop, clear data, disable/enable, uninstall, and install `.apk` files.
- **File Manager**: Browse device storage, quick-access shortcuts (`/sdcard`, `Download`, `DCIM`, `Documents`, `/`), push, pull, and delete files.
- **Flash (ADB / Fastboot)**: Preset partition flashing (`boot`, `init_boot`, `recovery`, `vendor_boot`, `dtbo`, `vbmeta`), ADB sideload, custom partition flash/boot/erase, and command runner with live log.
- **Firmware Downloads**: Direct-link downloader with resume (`Range` header) and MD5 verification, plus official Xiaomi/Redmi/POCO ROM search via `XiaomiFirmwareUpdater/miui-updates-tracker` and fast Aliyun SGP CDN mirror selection.
- **Qualcomm EDL**: Sahara/Firehose client wrapper (`bkerler/edl`) using a strictly bring-your-own-loader model via the local `loaders/` folder.
- **MediaTek & Samsung**: Separate pages for MediaTek (`mtkclient`) and Samsung Download Mode (`Heimdall` / Odin-style slots).
- **Settings & Onboarding**: First-run setup wizard, **6 languages** (English, Russian, Polish, Chinese, Portuguese, Turkish; defaults to system language), **Dark / Light / System** theme, and **Simple / Advanced** mode (Simple mode focuses on ADB sideload, `boot`, and `recovery`).

## Qualcomm EDL & Firehose Loaders
LIAF does **not** ship with built-in Firehose loaders (`.elf` / `.mbn` / `.bin`). However, you can obtain loaders for your own device separately — for example from [bkerler/Loaders](https://github.com/bkerler/Loaders) (full community collection) or **Firehose Finder** (if you need to locate one or multiple loaders for a specific chipset/model).

There are **two ways** to use your Firehose loader in LIAF:
1. **Pick a file directly in the app**: open the **EDL** page and select your `.elf` / `.mbn` / `.bin` loader via the file picker.
2. **Use the `loaders/` folder**: place one or more loaders into the local `loaders/` directory next to the app and pick from the list inside the **EDL** page.

## Build
Requires Windows 10/11 and .NET 10 SDK:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Or run `dotnet build LIAF.slnx -p:Platform=x64 -r win-x64`.

## Author & Links
- **Author**: LIECO
- **Telegram**: https://t.me/weco12
- **GitHub**: https://github.com/LIECOTI

## License & Legal Notice
Licensed under **GPL-3.0** (see [LICENSE](LICENSE)) for compatibility with GPL-3.0 open-source components.

This repository does **not** include, bundle, or redistribute proprietary Qualcomm/OEM drivers, leaked Firehose loaders (`.elf`/`.mbn`), or authentication-bypass tooling.
