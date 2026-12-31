# Phoenix Vision 7.2

Phoenix Vision is a Windows desktop file viewer with Explorer integration, thumbnail handlers, native Windows OCR (including Arabic and right-to-left text), and translation support.

## Features
- Quick preview from Windows Explorer with the Space key.
- Image, PDF, Office, archive and text-file preview.
- Explorer thumbnail extension with diagnostic and repair commands.
- Native Windows OCR and text selection/translation.
- Multi-monitor and DPI-aware adaptive windows.
- Offline packaging with bundled Ghostscript and ImageMagick engines.

## Requirements
- Windows 10 version 1809 or later, or Windows 11 (x64).
- .NET Framework 4.8 or later.
- Inno Setup 7 is recommended for building the offline installer.

## Build
The release workflow compiles `PhoenixVision.exe` and `PhoenixThumbs.dll`, runs the adaptive-layout tests, prepares the offline engines and creates the Windows installer. The CI workflow validates compilation, tests and required installer assets on pushes and pull requests.

## Repository layout
- `src/`: application, preview engines, OCR and thumbnail integration.
- `tests/`: unit and functional test programs.
- `assets/`: application and installer artwork.
- `licenses/`: third-party notices and license texts.
- `Compiler.ps1`, `PhoenixVision_Offline.iss`: local build and installer scripts.

Download the latest Windows installer from [GitHub Releases](https://github.com/Karonxcx/PhoenixVision/releases/latest).


## Developer

**Karonxcx** — [GitHub profile](https://github.com/Karonxcx).
