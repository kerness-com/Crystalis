# Regenerate the Windows resources from the same WPF drawing as the title bar.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$xml = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'vectors/Mark.xaml') -Raw
$mark = [Windows.Markup.XamlReader]::Parse($xml)['CrystalisMark']
$sizes = 256,128,96,64,48,40,32,24,20,16
$frames = @{}
foreach ($size in $sizes) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $drawing = $visual.RenderOpen()
    $drawing.DrawImage($mark, [Windows.Rect]::new(0,0,$size,$size))
    $drawing.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    $frames[$size] = $stream.ToArray()
    $stream.Dispose()
}
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '../../crystalis_app/Assets/crystalis.png'), $frames[256])
$writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot '../../crystalis_app/Assets/crystalis.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    foreach ($size in $sizes) {
        $writer.Write([byte]($size % 256))
        $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$size].Length)
        $writer.Write([uint32]$offset)
        $offset += $frames[$size].Length
    }
    foreach ($size in $sizes) { $writer.Write([byte[]]$frames[$size]) }
} finally { $writer.Dispose() }
