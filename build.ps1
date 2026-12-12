param([string]$ProjectRoot = $PSScriptRoot)

$ErrorActionPreference = 'Stop'
$sourceDirectory = Join-Path $ProjectRoot 'src'
$buildDirectory = Join-Path $ProjectRoot 'build'
$intermediate = Join-Path $buildDirectory 'obj'
New-Item -ItemType Directory -Path $intermediate -Force | Out-Null

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) { throw 'The Windows .NET Framework C# compiler was not found.' }

$logoSource = Join-Path $ProjectRoot 'assets\springra1n-logo.png'
$headerPath = Join-Path $intermediate 'springra1n-logo.png'
$iconPath = Join-Path $intermediate 'springra1n.ico'
$artworkSource = Join-Path $sourceDirectory 'ShellIconArtwork.cs'
$artworkLibrary = Join-Path $intermediate 'ShellIconArtwork.dll'
Add-Type -AssemblyName System.Drawing
& $compiler /nologo /warn:4 /warnaserror /target:library "/out:$artworkLibrary" /r:System.Drawing.dll $artworkSource
if ($LASTEXITCODE -ne 0) { throw "Small icon renderer build failed with code $LASTEXITCODE." }
[void][Reflection.Assembly]::Load([IO.File]::ReadAllBytes($artworkLibrary))
$art = [System.Drawing.Bitmap]::new($logoSource)
$sizes = @(16, 20, 24, 28, 32, 36, 40, 48, 64, 96, 128, 256)
$images = [Collections.Generic.List[byte[]]]::new()
try {
    $pixelFormat = [System.Drawing.Imaging.PixelFormat]::Format32bppArgb
    $pixels = $art.LockBits([System.Drawing.Rectangle]::new(0, 0, $art.Width, $art.Height),
        [System.Drawing.Imaging.ImageLockMode]::ReadOnly, $pixelFormat)
    $left = $art.Width
    $top = $art.Height
    $right = -1
    $bottom = -1
    try {
        $row = [byte[]]::new($art.Width * 4)
        for ($y = 0; $y -lt $art.Height; $y++) {
            $address = [IntPtr]::Add($pixels.Scan0, $y * $pixels.Stride)
            [Runtime.InteropServices.Marshal]::Copy($address, $row, 0, $row.Length)
            for ($x = 0; $x -lt $art.Width; $x++) {
                if ($row[$x * 4 + 3] -ge 160) {
                    $left = [Math]::Min($x, $left)
                    $right = [Math]::Max($x, $right)
                    $top = [Math]::Min($y, $top)
                    $bottom = $y
                }
            }
        }
    } finally { $art.UnlockBits($pixels) }

    if ($right -lt $left -or $bottom -lt $top) { throw 'The logo has no visible pixels.' }
    # Keep a clear margin around the existing edge while using more of the icon canvas.
    $span = [Math]::Min([Math]::Min($art.Width, $art.Height), [Math]::Max($right - $left, $bottom - $top) + 25)
    $sourceX = [Math]::Max(0, [Math]::Min(($left + $right - $span) -shr 1, $art.Width - $span))
    $sourceY = [Math]::Max(0, [Math]::Min(($top + $bottom - $span) -shr 1, $art.Height - $span))
    $sourceBounds = [System.Drawing.Rectangle]::new($sourceX, $sourceY, $span, $span)

    $headerSize = 512
    $canvas = [System.Drawing.Bitmap]::new($headerSize, $headerSize, $pixelFormat)
    $graphics = [System.Drawing.Graphics]::FromImage($canvas)
    $attributes = [System.Drawing.Imaging.ImageAttributes]::new()
    try {
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $attributes.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
        $graphics.DrawImage($art, [System.Drawing.Rectangle]::new(0, 0, $headerSize, $headerSize),
            $sourceBounds.X, $sourceBounds.Y, $sourceBounds.Width, $sourceBounds.Height,
            [System.Drawing.GraphicsUnit]::Pixel, $attributes)
        $canvas.Save($headerPath, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $attributes.Dispose()
        $graphics.Dispose()
        $canvas.Dispose()
    }
} finally { $art.Dispose() }

foreach ($size in $sizes) {
    $iconArtwork = [ShellIconArtwork]::Render($size)
    $entry = [System.IO.MemoryStream]::new()
    try {
        $iconArtwork.Save($entry, [System.Drawing.Imaging.ImageFormat]::Png)
        $images.Add($entry.ToArray())
    } finally {
        $entry.Dispose()
        $iconArtwork.Dispose()
    }
}
$writer = [IO.BinaryWriter]::new([IO.File]::Create($iconPath))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $writer.Write([byte]($sizes[$i] % 256))
        $writer.Write([byte]($sizes[$i] % 256))
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$images[$i].Length)
        $writer.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($entryBytes in $images) { $writer.Write([byte[]]$entryBytes) }
} finally { $writer.Dispose() }

$sources = @('Program.cs', 'RespringSession.cs', 'UsbMux.cs', 'DeviceModels.cs', 'AppTheme.cs') |
    ForEach-Object { Join-Path $sourceDirectory $_ }
$manifest = Join-Path $sourceDirectory 'RespringUsb.manifest'
$destination = Join-Path $buildDirectory 'springra1n.exe'
& $compiler /nologo /warn:4 /warnaserror /codepage:65001 /target:winexe /platform:anycpu /optimize+ `
    "/win32manifest:$manifest" "/win32icon:$iconPath" "/resource:$headerPath,Springra1n.Logo.png" `
    "/resource:$iconPath,Springra1n.Windows.ico" "/out:$destination" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.Linq.dll @sources
if ($LASTEXITCODE -ne 0) { throw "Build failed with code $LASTEXITCODE." }
Write-Output "Built $destination"
