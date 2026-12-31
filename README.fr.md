# Phoenix Vision v7.2

**Phoenix Vision** est une visionneuse rapide pour Windows (touche **Espace** dans l'Explorateur), accompagnée d'un gestionnaire de vignettes de l'Explorateur Windows, d'un moteur **OCR natif Windows (Arabe / Multilingue — Live Text)** et de la **traduction intégrée** sur images et documents PDF.

Développé par **AMRANI Hani**.

---

## Fonctionnalités principales

- **Aperçu rapide universel (`Espace`)** : affiche instantanément les fichiers sélectionnés dans l'Explorateur Windows :
  - Images raster et formats graphiques avancés (PSD, AI, EPS, SVG, etc.) avec affinage progressif au zoom jusqu'à 3 200 px.
  - Documents **PDF** et documents **Office**.
  - Archives **ZIP / TAR** (jusqu'à 5 000 entrées) et fichiers texte (premiers 64 Ko).
  - Fiche détaillée (format, taille, dates, chemin, miniature et propriétés multimédias Windows) pour les autres types de fichiers et dossiers.
- **Interface adaptative aux écrans** : les fenêtres d'aperçu et de paramètres s'adaptent automatiquement à la résolution, au facteur d'échelle DPI et au moniteur actif (multi-écrans), en conservant des marges confortables sur les petits écrans avec barre d'outils et barre d'infos réactives.
- **Vignettes de l'Explorateur Windows** (`PhoenixThumbs.dll`) : génération de miniatures directement dans l'Explorateur Windows, avec outil de diagnostic (`/check-thumbs`) et réparation (`/repair-thumbs`).
- **OCR natif Windows (Live Text) & Traduction** : sélection de texte et traduction directement sur les images, PDF, AI, PSD, documents Office et fichiers texte (support multilingue dont l'arabe / RTL).
- **Mode hors ligne** : conçu pour fonctionner avec des moteurs embarqués **Ghostscript** et **ImageMagick** sans dépendance externe.

---

## Structure du projet

```text
PhoenixVision/
├── src/                         # Code source C# (.NET Framework 4.8)
│   ├── PhoenixVision.cs         # Application principale & interface
│   ├── PhoenixThumbs.cs         # Extension de vignettes Explorateur Windows
│   ├── SharedConfig.cs          # Configuration, OCR et traduction
│   ├── NativePdfEngine.cs       # Rendu PDF
│   ├── NativeWindowsOcrEngine.cs# Intégration OCR Windows natif
│   ├── QuickViewDocuments.cs    # Aperçu documents Office & texte
│   ├── UniversalFilePreview.cs  # Aperçu universel (archives, fiches, dossiers)
│   ├── WindowsRasterDecoder.cs  # Décodage d'images Windows
│   ├── ThumbnailRegistration.cs # Enregistrement COM des vignettes
│   ├── ThumbnailShellCheck.cs   # Vérification des vignettes Explorateur
│   └── ThumbnailStream.cs       # Flux de lecture pour vignettes
├── tests/                       # Suite de tests unitaires et fonctionnels
├── assets/                      # Icônes et bannières de l'installateur
├── licenses/                    # Licences et notices tierces (Ghostscript, ImageMagick)
├── Compiler.ps1                 # Script PowerShell de compilation & packaging
├── PhoenixVision_Offline.iss    # Script Inno Setup (installateur hors ligne)
└── Lisez-moi.txt                # Notes de version v7.2
```

---

## Prérequis

- **Windows 10** (version 1809 ou ultérieure) ou **Windows 11** en **x64**
- **.NET Framework 4.8** (inclut `csc.exe` dans `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\`)
- Pour générer l'installateur complet hors ligne :
  - **Inno Setup 7** (`ISCC.exe`)
  - **Ghostscript 10.08.1** (Windows x64) dans `engines\gs\`
  - **ImageMagick 7.1.2-39** (Windows x64) dans `engines\magick\`

---

## Compilation

### Compiler uniquement l'application et la DLL de vignettes

```powershell
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path bin -Force | Out-Null

& $csc /nologo /optimize+ /platform:x64 /target:winexe /out:bin\PhoenixVision.exe `
  /win32icon:assets\phoenix_eye.ico /resource:assets\phoenix_eye.png,PhoenixEye.png `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll `
  /r:System.Core.dll /r:System.IO.Compression.dll /r:System.Xml.dll `
  src\SharedConfig.cs src\NativeWindowsOcrEngine.cs src\ThumbnailRegistration.cs `
  src\ThumbnailShellCheck.cs src\UniversalFilePreview.cs src\NativePdfEngine.cs `
  src\WindowsRasterDecoder.cs src\QuickViewDocuments.cs src\PhoenixVision.cs

& $csc /nologo /optimize+ /platform:x64 /target:library /out:bin\PhoenixThumbs.dll `
  /r:System.Drawing.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.Xml.dll `
  src\SharedConfig.cs src\NativeWindowsOcrEngine.cs src\NativePdfEngine.cs `
  src\WindowsRasterDecoder.cs src\QuickViewDocuments.cs src\ThumbnailStream.cs `
  src\PhoenixThumbs.cs
```

### Générer l'installateur hors ligne complet

Une fois les moteurs placés dans `engines\gs\` et `engines\magick\` :

```powershell
.\Compiler.ps1 -InnoCompiler "C:\Program Files\Inno Setup 7\ISCC.exe" -OutputDirectory ".\Output"
```

---

## Licences & composants tiers

Les licences et notices des composants tiers utilisés par l'installateur hors ligne se trouvent dans le dossier `licenses/` :

- **Ghostscript** (`licenses/Ghostscript-COPYING.txt`) — distribué sous AGPLv3 ou licence commerciale.
- **ImageMagick** (`licenses/LICENSE.txt` et `licenses/NOTICE.txt`) — distribué sous la licence ImageMagick.
