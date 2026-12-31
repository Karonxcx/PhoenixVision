param(
    [Parameter(Mandatory=$true)][string]$InnoCompiler,
    [Parameter(Mandatory=$true)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    foreach ($required in @($compiler, $InnoCompiler, 'engines\gs\bin\gswin64c.exe',
        'engines\gs\bin\gsdll64.dll', 'engines\magick\magick.exe')) {
        if (-not (Test-Path -LiteralPath $required)) { throw "Required file is missing: $required" }
    }
    # The offline .NET Framework installer is optional; Inno Setup includes it only when present.
    New-Item -ItemType Directory -Path bin,$OutputDirectory -Force | Out-Null
    & $compiler /nologo /optimize+ /platform:x64 /target:winexe /out:bin\PhoenixVision.exe /win32icon:assets\phoenix_eye.ico /resource:assets\phoenix_eye.png,PhoenixEye.png /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.Xml.dll src\SharedConfig.cs src\NativeWindowsOcrEngine.cs src\ThumbnailRegistration.cs src\ThumbnailShellCheck.cs src\UniversalFilePreview.cs src\NativePdfEngine.cs src\WindowsRasterDecoder.cs src\QuickViewDocuments.cs src\PhoenixVision.cs
    if ($LASTEXITCODE -ne 0) { throw 'Phoenix Vision compilation failed.' }
    & $compiler /nologo /optimize+ /platform:x64 /target:library /out:bin\PhoenixThumbs.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.Xml.dll src\SharedConfig.cs src\NativeWindowsOcrEngine.cs src\NativePdfEngine.cs src\WindowsRasterDecoder.cs src\QuickViewDocuments.cs src\ThumbnailStream.cs src\PhoenixThumbs.cs
    if ($LASTEXITCODE -ne 0) { throw 'Thumbnail component compilation failed.' }
    $out = (Resolve-Path -LiteralPath $OutputDirectory).Path
    & $InnoCompiler "/O$out" PhoenixVision_Offline.iss
    if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
}
finally { Pop-Location }
