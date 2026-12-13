<p align="center">
  <img src="src/GunlukArsiv/Assets/logo.png" width="96" alt="GunlukArsiv logo" />
</p>

<h1 align="center">GunlukArsiv</h1>

<p align="center">
  A free, open source, offline and minimal journaling app for Windows.<br/>
  Your entries always belong to you: plain <b>TXT</b> files you can open in Notepad.
</p>

<p align="center"><a href="README.md">Türkçe</a></p>

![Light theme](docs/screenshots/02-yazilmis-gunluk-light.png)

## Why GunlukArsiv?

- **No account, no subscription, no ads.** No telemetry or analytics. Never goes online by default.
- **Optional update notification and automatic updates.** Turn them on in Settings to be told when a new version is out,
  or to have it downloaded and installed for you (both off by default).
- **Open and write.** The app opens today's entry; no button to press.
- **Built not to lose data.** Atomic autosave 750 ms after you stop typing.
- **No lock-in.** Entries are standard, unencrypted UTF-8 TXT files that survive uninstalling the app.

## Features

- Today's entry opens automatically; word and character counters; full Turkish character and emoji support.
- Autosave (750 ms), Ctrl+S, save on close and on day switch, atomic writes, your text is kept in the editor if a save fails.
- Archive grouped by year and month, newest first; only days with an entry are listed.
- Search by date (`december 13`, `2026-12`, `13.12.2026`), content or words; use `"quotes"` for whole words.
- Edit past entries, delete with confirmation (to the Recycle Bin), export a single entry.
- Light / dark / system theme, bundled typewriter-style journal fonts (Courier Prime by default), font size, line spacing, collapsible sidebar, focus mode (F11).
- Soft, tactile typing sounds while you write: five sound profiles (Soft Typewriter, Creamy, Deep Thock, Soft ASMR,
  Classic Typewriter), volume, natural variation, separate Enter / Space / deletion switches and a sound test area in settings.
- Typewriter mode: while you type the view glides in to your line, menus hide, and like a typewriter the cursor stays centred while the paper slides; it returns to normal when you stop (can be turned off).
- Startup animation: the GünlükArşiv wordmark is typed out letter by letter in your theme (Esc skips it; can be turned off).
- Change the journal folder (with an option to move entries), open the folder, export everything as one TXT, import TXT entries, ZIP backup.
- Turkish (default) and English UI.
- Midnight detection: your text is never moved to the new day; a notice lets you switch to today.

Shortcuts: Ctrl+S save · Ctrl+F search · Ctrl+B sidebar · Ctrl+T today · Ctrl+E export · Ctrl+Z / Ctrl+Y undo / redo · F11 focus mode · Esc exit focus mode / settings.

## Installation

1. Download `GunlukArsiv-Setup-v1.4.0.exe` from [GitHub Releases](https://github.com/omurbektass/gunlukarsiv/releases).
2. Run it. The wizard asks for the license, the app location (default `C:\Program Files\GunlukArsiv`) and the **journal location**.
3. Optionally create a desktop shortcut. A Start menu shortcut is always added.

- No separate .NET installation is needed (self-contained build). Requires 64-bit Windows 10 or 11.
- The installer is not code-signed, so SmartScreen may warn you ("More info → Run anyway"). A `.sha256` checksum is published with each release.
- Uninstall from Settings → Apps. **Your entries and settings are never deleted.** Upgrades keep them too.
- Silent install: `GunlukArsiv-Setup-v1.4.0.exe /VERYSILENT /JOURNALDIR="D:\Journal"`

## Where are entries stored?

By default under your real Documents folder (resolved through the Windows Known Folders API):
`Documents\GunlukArsiv\Gunlukler\YYYY\MM\YYYY-MM-DD.txt` — one file per date, containing only your text (UTF-8 without BOM). Empty days create no file. Settings live in `%APPDATA%\GunlukArsiv\settings.json`.

## Privacy

By default GunlukArsiv never opens a network connection. The GitHub link in Settings opens in your browser only if you click it.

**Update checks (optional, off by default).** If you turn them on in Settings → General → Updates, the app asks
`api.github.com` for the latest version information each time it starts (and once a day if it stays open). Your entries,
settings or any identifiers are never sent, but as with any internet request GitHub can see your IP address. If a new version
exists a notice appears at the top and you can open the download page in your browser. If you also turn on "Download and
install new versions automatically", the installer is downloaded only from this project's GitHub Release, its SHA-256
checksum is verified, your text is saved, Windows asks for administrator approval, and the app closes, updates and reopens.
The installer is not digitally signed: the checksum catches a corrupted download but does not protect against a
compromised GitHub account. Your entries and settings are kept when you
install the new version. "Check now" performs a one-off check even when the setting is off.

> ⚠️ **Important:** entries are **unencrypted** TXT files. Other users and programs with access to the folder can read them. Protect your Windows account, consider disk encryption (e.g. BitLocker), and note that putting the folder inside a sync folder such as OneDrive uploads your entries to that service.

## Building from source

Requirements: Windows 10/11, [.NET 10 SDK](https://dotnet.microsoft.com/download), and [Inno Setup 6](https://jrsoftware.org/isinfo.php) for the installer.

```powershell
dotnet build GunlukArsiv.sln -c Release
dotnet test GunlukArsiv.sln -c Release
dotnet run --project src/GunlukArsiv
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -Version 1.4.0
```

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and [docs/TESTING.md](docs/TESTING.md) (Turkish).

## Contributing & license

See [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md). Released under the [MIT License](LICENSE).
