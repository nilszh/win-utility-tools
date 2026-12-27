# Draws brand\wut.png and src\app.ico from brand\wut.svg. Call: powershell -ExecutionPolicy Bypass -File brand\build.ps1
param([string]$Single) # optional folder for the single icon sizes
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$root = Split-Path $PSScriptRoot
$paths = @(([xml](Get-Content "$PSScriptRoot\wut.svg" -Raw -Encoding UTF8)).svg.path)
# 24 px does not fit evenly into the grid of 16 and therefore has its own paths on whole pixels.
$paths24 = @(([xml]'<svg><path fill="#15181d" d="M3 0H21L24 3V21L21 24H3L0 21V3Z"/><path fill="#2dd4bf" d="M8 5H16V8H14V17H10V8H8Z"/><path fill="none" stroke="#edf0f3" stroke-width="3" d="M5.5 5V15.5L7.5 17.5H10L12 15.5L14 17.5H16.5L18.5 15.5V5"/></svg>').svg.path)

function Get-Png([int]$size) {
    $color = { param($s) if ($s -and $s -ne 'none') { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($s)) } }
    $visual = New-Object Windows.Media.DrawingVisual
    $context = $visual.RenderOpen()
    if ($size -eq 24) { $grid = 24; $list = $paths24 } else { $grid = 16; $list = $paths }
    $context.PushTransform((New-Object Windows.Media.ScaleTransform ($size / $grid), ($size / $grid)))
    foreach ($p in $list) {
        $pen = $null
        if ($p.stroke) { $pen = New-Object Windows.Media.Pen (& $color $p.stroke), ([double]$p.'stroke-width') }
        $context.DrawGeometry((& $color $p.fill), $pen, [Windows.Media.Geometry]::Parse($p.d))
    }
    $context.Close()
    $bitmap = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = New-Object IO.MemoryStream
    $encoder.Save($stream)
    , $stream.ToArray()
}

[IO.File]::WriteAllBytes("$PSScriptRoot\wut.png", (Get-Png 512))

$sizes = 16, 24, 32, 48, 256
$images = @($sizes | ForEach-Object { , (Get-Png $_) })
$stream = New-Object IO.MemoryStream
$writer = New-Object IO.BinaryWriter $stream
$writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = [byte]($sizes[$i] % 256) # 0 stands for 256
    $writer.Write($s); $writer.Write($s); $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]32)
    $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($i in $images) { $writer.Write($i) }
[IO.File]::WriteAllBytes("$root\src\app.ico", $stream.ToArray())

if ($Single) {
    New-Item -ItemType Directory -Force $Single | Out-Null
    for ($i = 0; $i -lt $sizes.Count; $i++) { [IO.File]::WriteAllBytes((Join-Path $Single "icon-$($sizes[$i]).png"), $images[$i]) }
}
