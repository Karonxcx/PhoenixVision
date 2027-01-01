<p align="center">
  <img src="assets/phoenix_eye.png" alt="Phoenix Vision 7.2" width="220" />
</p>

<h1 align="center">Phoenix Vision 7.2</h1>

<p align="center"><strong>Windows file viewer</strong></p>

<p align="center"><code>Windows</code> &nbsp;·&nbsp; <code>MIT</code> &nbsp;·&nbsp; <a href="https://github.com/Karonxcx/PhoenixVision/releases">Releases</a></p>

---

## Interface preview

<p align="center">
  <img src="docs/screenshots/settings.png" alt="Phoenix Vision settings dashboard in the dark theme" width="850" />
</p>

*Rendered preview of the settings dashboard.*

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
The local build process compiles `PhoenixVision.exe` and `PhoenixThumbs.dll`, prepares the offline engines and creates the Windows installer. Run the adaptive-layout tests and verify all bundled engine files before packaging. The offline .NET Framework installer is optional; when present, the installer can include it for fully offline setup.

## Repository layout
- `src/`: application, preview engines, OCR and thumbnail integration.
- `tests/`: unit and functional test programs.
- `assets/`: application and installer artwork.
- `licenses/`: third-party notices and license texts.
- `Compiler.ps1`, `PhoenixVision_Offline.iss`: local build and installer scripts.

Download the latest Windows installer from [GitHub Releases](https://github.com/Karonxcx/PhoenixVision/releases/latest).


## Developer

**Karonxcx** — [GitHub profile](https://github.com/Karonxcx).


## Languages

Phoenix Vision retains its multilingual text-processing capabilities, including Arabic and right-to-left OCR. Project documentation, repository presentation and release notes are maintained in English.

## Licensing

The original Phoenix Vision source is released under the [MIT License](LICENSE). Third-party engine licenses and attribution notices are provided in the [licenses directory](licenses/README.md). The MIT License does not replace or override those third-party terms.

## Contributing and project guide

See [CONTRIBUTING.md](CONTRIBUTING.md) for reporting issues and submitting changes, and the [project guide](docs/PROJECT_GUIDE.md) for usage and development notes.
