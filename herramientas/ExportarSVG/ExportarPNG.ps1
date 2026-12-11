# ExportarPNG.ps1 - Convierte un SVG de ExportarSVG.lsp a PNG o JPEG de alta resolucion
# Uso: ExportarPNG.ps1 <svg> <salida> <ancho_px> <alto_px> <ppp> [png|jpg] [calidad]
#   ancho/alto en px a 96 ppp (los del SVG); ppp = resolucion final (ej. 300).
# Renderiza con Microsoft Edge (o Chrome) en modo headless, con fondo
# transparente (PNG) o blanco (JPEG), y escribe la resolucion en la imagen
# para que Office la inserte al mismo tamano que el SVG.
# Codigos de salida: 0 ok, 2 sin navegador, 3 sin PNG, 4 error
param([string]$svg, [string]$out, [int]$w, [int]$h, [int]$dpi = 300,
      [string]$fmt = 'png', [int]$q = 92)
$ErrorActionPreference = 'Stop'
try {
    $nav = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
             "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
             "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
             "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe",
             "$env:LOCALAPPDATA\Google\Chrome\Application\chrome.exe") |
           Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $nav) { exit 2 }
    if ($dpi -lt 96) { $dpi = 96 }
    $inv = [Globalization.CultureInfo]::InvariantCulture
    $f = [string]::Format($inv, "{0:0.####}", $dpi / 96.0)
    $tmp = Join-Path $env:TEMP ("esv_" + [guid]::NewGuid().ToString("N"))
    $jpg = ($fmt -eq 'jpg')
    if ($jpg) { $png = "$tmp.png" } else { $png = $out }
    if (Test-Path $out) { Remove-Item $out -Force }
    $uri = ([uri]$svg).AbsoluteUri
    $a = @("--headless=new", "--disable-gpu", "--hide-scrollbars", "--no-first-run",
           "--no-default-browser-check", "--disable-extensions",
           "--user-data-dir=`"$tmp`"",
           "--default-background-color=00000000",
           "--force-device-scale-factor=$f",
           "--window-size=$w,$h",
           "--screenshot=`"$png`"",
           "`"$uri`"")
    $p = Start-Process -FilePath $nav -ArgumentList $a -PassThru -WindowStyle Hidden
    if (-not $p.WaitForExit(60000)) { try { $p.Kill() } catch {} }
    for ($i = 0; $i -lt 40 -and -not (Test-Path $png); $i++) { Start-Sleep -Milliseconds 250 }
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    if (-not (Test-Path $png)) { exit 3 }

    # Resolucion (ppp) dentro de la imagen
    Add-Type -AssemblyName System.Drawing
    $bytes = [IO.File]::ReadAllBytes($png)
    $ms = New-Object IO.MemoryStream(, $bytes)
    $img = [Drawing.Image]::FromStream($ms)
    if ($jpg) {
        # JPEG: sin transparencia, sobre fondo blanco
        $bmp = New-Object Drawing.Bitmap($img.Width, $img.Height, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
        $g = [Drawing.Graphics]::FromImage($bmp)
        $g.Clear([Drawing.Color]::White)
    } else {
        $bmp = New-Object Drawing.Bitmap($img.Width, $img.Height, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [Drawing.Graphics]::FromImage($bmp)
    }
    $g.DrawImage($img, 0, 0, $img.Width, $img.Height)
    $g.Dispose(); $img.Dispose(); $ms.Dispose()
    $bmp.SetResolution($dpi, $dpi)
    if ($jpg) {
        if ($q -lt 30) { $q = 30 }; if ($q -gt 100) { $q = 100 }
        $enc = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
        $ep = New-Object Drawing.Imaging.EncoderParameters(1)
        $ep.Param[0] = New-Object Drawing.Imaging.EncoderParameter([Drawing.Imaging.Encoder]::Quality, [long]$q)
        $bmp.Save($out, $enc, $ep)
        Remove-Item $png -Force -ErrorAction SilentlyContinue
    } else {
        $bmp.Save($out, [Drawing.Imaging.ImageFormat]::Png)
    }
    $bmp.Dispose()
    exit 0
} catch {
    exit 4
}
