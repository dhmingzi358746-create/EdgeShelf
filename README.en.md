<div align="center">

# EdgeShelf

**A Windows edge shelf for collecting screenshots and dragging files in batches**

Collect WeChat screenshots, gather files from different folders, and combine images into a PDF locally.

Windows 10 / 11 x64 · 中文 / English · No separate .NET installation needed

[简体中文](README.md) · **English**

**Download v0.1.3** · [Windows portable ZIP](https://github.com/dhmingzi358746-create/EdgeShelf/releases/download/v0.1.3/EdgeShelf-v0.1.3-win-x64.zip) · [Standalone EXE](https://github.com/dhmingzi358746-create/EdgeShelf/releases/download/v0.1.3/EdgeShelf-v0.1.3-win-x64.exe) · [Latest release](https://github.com/dhmingzi358746-create/EdgeShelf/releases/latest)

**Source available · Noncommercial use only** — [PolyForm Noncommercial 1.0.0](LICENSE.md)

</div>

## Three ways to use EdgeShelf

| What you need to do | How EdgeShelf helps |
| --- | --- |
| Take several screenshots before sending them | Capture with WeChat `Alt + A`, Windows `Win + Shift + S`, or QQ `Ctrl + Alt + A`. Images are collected when they reach the clipboard, ready to select and drag out together |
| Send files from different folders | Drop files and folders onto the shelf, then drag any selected card to send the group to an application that accepts file drops |
| Turn several screenshots into one PDF attachment | Select images and right-click to combine them into a PDF with one image per page. Drag the saved PDF into an AI chat or another application that accepts PDFs |

**Capture → Collect on the shelf → Select images → Combine into a PDF locally → Drag into a chat that accepts PDFs.**

PDF creation runs locally. The output contains images, with no OCR or compression. Image understanding and upload limits depend on the receiving platform.

## Preview

<p align="center">
  <img src="docs/images/edgeshelf-preview.png" alt="EdgeShelf in English: a dark edge-attached shelf with a drop area and selection controls" width="300" />
</p>
<p align="center"><sub>Actual application screenshot · English interface · Empty shelf</sub></p>

If EdgeShelf helps you, consider giving this repository a **Star** to support future updates. Problems and suggestions are welcome in [Issues](https://github.com/dhmingzi358746-create/EdgeShelf/issues).

## What is EdgeShelf?

EdgeShelf is a Windows desktop utility that keeps screenshots, temporary files, and folders in a collapsible shelf at the right edge of the screen. Use it to gather images or collect files from different locations before dragging them into an application that accepts file drops.

It stays collapsed when idle. Click the edge handle to open it, or drag files to the edge to expand it automatically. Imported files are referenced by their original paths. Save important images separately.

## Features

| Feature | Current behavior |
| --- | --- |
| Cross-app screenshot workflow | Capture with Windows `Win + Shift + S`, WeChat `Alt + A`, QQ `Ctrl + Alt + A`, or other screenshot shortcuts; clipboard images are added automatically |
| Files and folders | Drop multiple items from File Explorer; cards show filenames, and only the original paths are stored |
| Combine images into a PDF | Select images, right-click to create a multi-page PDF, then drag the generated PDF into an AI chat or another application that accepts PDFs |
| Box selection and multi-file drag | Start box selection on unselected cards, list whitespace, or the top drop-hint area; drag a selected card to export the group, or click whitespace to clear selection |
| Collapsible edge panel | Hover reveals the handle; clicking opens the shelf; incoming file drags expand it automatically; it retracts about 3 seconds after the pointer leaves |
| Preview and pinning | Screenshot thumbnails and double-click preview; shelf files remain draggable while previews are open; pinning prevents automatic expiry |
| Screenshot retention | Keep captures for 1 hour, 24 hours, 7 days, or forever; the default is 24 hours |
| Tray settings | Show the shelf, toggle startup, choose retention, switch Chinese / English, or exit |
| Local persistence | Restore items and settings after restart, with an unavailable-file indicator |

> EdgeShelf listens for clipboard images, not just screenshots. Images copied in other applications may also be collected. Outgoing drags use Windows file-drop data; acceptance depends on the receiving application.

## Getting started

1. **Open the shelf:** launch the app, move the pointer to the right-edge trigger area, and click the revealed handle. Alternatively, use **Show shelf** in the tray menu.
2. **Capture an image:** use `Win + Shift + S`. Once the capture reaches the clipboard, it is added automatically.
3. **Collect files:** drag files or folders from File Explorer to the right edge, wait for the shelf to expand, and drop them.
4. **Select files.** Click a card to select it or click whitespace to clear the selection. With the shelf focused, press `Ctrl + A` to select all items.
5. **Box-select and export.** Start a selection on an unselected card, list whitespace, or the **Drop files here** area. Hold the pointer near the bottom or top of the list to keep scrolling. Release the mouse button to stop. Drag any selected card to export the group to another app.
6. **Locate and manage files.** Right-click and choose **Open file location** to select the item in File Explorer. You can also pin or remove items from the context menu. Use **Delete selected** or `Delete` to remove selected items. Double-click a screenshot to preview it. You can still drag files while the preview is open.
7. **Prepare images for upload.** Right-click a selected image and choose **Combine N selected images into PDF**. EdgeShelf creates one page per image locally in top-to-bottom shelf order. The saved PDF appears selected on the shelf, ready to drag into a chat that accepts PDFs. Only the first frame of a GIF or multi-page TIFF is used.

### Settings

Right-click the **EdgeShelf icon in the Windows notification area**, including the hidden-icons panel if necessary. Settings currently live in this tray menu; there is no separate settings window.

- **语言 / Language → 中文 / English:** choose the interface language; the choice is saved.
- **Screenshot retention:** choose 1 hour, 24 hours, 7 days, or forever. Changing this setting recalculates expiry for existing unpinned screenshots from the time of the change.
- **Start with Windows:** enable or disable launch at sign-in.
- **Show shelf / Exit:** reveal the window or quit the application. The top-right `×` collapses the shelf and shows its handle; click the handle to reopen it.

The 3-second auto-collapse delay is currently built in, not user-configurable.

## Build and run

Get the Windows x64 app from [GitHub Releases](https://github.com/dhmingzi358746-create/EdgeShelf/releases/latest). **Download ZIP** under the green **Code** button contains only source code.

Extract the ZIP and run `EdgeShelf.exe`, or run the standalone EXE directly. Both builds include .NET. To upgrade, exit EdgeShelf from the system tray before replacing the executable. Keep its original name and location to preserve the startup shortcut.

### Requirements

- Intended for Windows 10 / 11 x64.
- **.NET 10 SDK** for building; a runtime-only installation is not enough.
- NuGet access for the initial dependency restore.

Run in Windows PowerShell:

```powershell
git clone https://github.com/dhmingzi358746-create/EdgeShelf.git
cd EdgeShelf
dotnet restore
dotnet run -c Release
```

### Publish a self-contained executable

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true
```

Output:

```text
bin/Release/net10.0-windows/win-x64/publish/EdgeShelf.exe
```

This package includes the .NET runtime, so the target computer does not need a separate .NET installation. Keep `IncludeNativeLibrariesForSelfExtract=true` to bundle WPF's native libraries.

## Local data and privacy

```text
%LOCALAPPDATA%/EdgeShelf/
├── cache/          Collected image cache
├── items.json      Paths, pin states, and expiry times
└── settings.json   Retention, startup, and language settings
```

- EdgeShelf itself does not upload screenshots or file contents and requires no account or cloud service. Files handed to another application are handled by that application.
- Imported files and folders stay at their original paths. Moving, renaming, or deleting the source can make a shelf entry unavailable.
- `items.json` contains local file paths. Check diagnostic files for personal information before sharing them.

> **Deletion behavior:** removing an imported file removes its shelf entry, not the original file. Removing a collected screenshot deletes its cached image. Expired, unpinned screenshots are also cleaned up automatically. Pinning prevents automatic expiry, not manual deletion. Save important images elsewhere.

## Built with

- **C# + WPF / .NET 10** for the desktop window and interaction layer.
- **[WPF UI](https://github.com/lepoco/wpfui) 4.3.0** for the dark theme and Fluent-style controls.
- **Windows clipboard notifications** to collect images as PNG files.
- **Windows file-drop data** to export selected items.
- **Local JSON storage** for entries and settings.

## Feedback and current scope

EdgeShelf is under active iteration and currently focuses on a right-edge Windows workflow. Multi-monitor setups, different DPI settings, and receiving applications need further compatibility testing. There is no macOS / Linux version, cloud sync, or separate settings window at present.

Report problems or suggest improvements through [Issues](https://github.com/dhmingzi358746-create/EdgeShelf/issues). Include your Windows version, display scaling, receiving app, reproduction steps, and a redacted screenshot where useful. Do not attach a complete personal cache or configuration containing sensitive paths.

For a ready-to-use Chinese introduction, see the [project introduction](docs/SHARING.zh-CN.md).

## License and acknowledgements

**EdgeShelf is source-available under the [PolyForm Noncommercial License 1.0.0](LICENSE.md). Only permitted noncommercial purposes are licensed; commercial use is not granted.**

- Noncommercial study, research, personal use, modification, and redistribution are permitted subject to the license terms.
- Commercial uses, including selling the project or derivatives, integrating them into commercial products, or providing paid services based on them, require separate permission from the rights holder.
- Redistribution must include the license terms or their URL, plus the required notice in [NOTICE](NOTICE).
- This is a summary: the definitions, permitted purposes, exceptions, and obligations in [LICENSE.md](LICENSE.md) govern. The software is provided as is.

Because it restricts commercial use, this is **source-available software**, not open source under the [OSI Open Source Definition](https://opensource.org/osd).

Thanks to [WPF UI](https://github.com/lepoco/wpfui) for controls and themes. Third-party components retain their own licenses, including WPF UI's MIT license. EdgeShelf's noncommercial terms do not change the licenses of those components themselves.
