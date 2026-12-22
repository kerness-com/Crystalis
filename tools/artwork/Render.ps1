# Use the same Windows renderer as the editor for WPF paths, gradients and alpha.
param([string]$Folder)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$jobs = Get-Content -Raw -LiteralPath "$Folder/jobs.json" | ConvertFrom-Json
$rows = foreach ($job in $jobs) {
    $source = [Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText("$Folder/$($job.stem).xaml"))
    if ($job.batches -gt 1 -or $job.kind -eq 'Petal') {
        $figures = [Windows.Media.PathGeometry]::CreateFromGeometry($source.Geometry).Figures
    }
    for ($i = 0; $i -lt $job.batches; $i++) {
        $drawing = $source
        if ($job.batches -gt 1 -or $job.kind -eq 'Petal') {
            $path = [Windows.Media.PathGeometry]::new()
            for ($j = $i; $j -lt $figures.Count; $j += $job.batches) {
                $path.Figures.Add($figures[$j])
                if ($job.kind -eq 'Petal') { break }
            }
            $drawing = [Windows.Media.GeometryDrawing]::new($source.Brush, $source.Pen, $path)
        }
        $bounds = $drawing.Bounds
        $x = [math]::Floor($bounds.Left)
        $y = [math]::Floor($bounds.Top)
        $w = [math]::Ceiling($bounds.Right) - $x
        $h = [math]::Ceiling($bounds.Bottom) - $y
        $scale = if ($job.kind -in 'Forest','Stars','Stone') { 1 } else { 2 }
        $visual = [Windows.Media.DrawingVisual]::new()
        $dc = $visual.RenderOpen()
        $dc.PushTransform([Windows.Media.ScaleTransform]::new($scale, $scale))
        $dc.PushTransform([Windows.Media.TranslateTransform]::new(-$x, -$y))
        $dc.DrawDrawing($drawing)
        $dc.Pop()
        $dc.Pop()
        $dc.Close()
        $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($w*$scale,$h*$scale,96,96,[Windows.Media.PixelFormats]::Pbgra32)
        $bitmap.Render($visual)
        $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
        $png = "$($job.stem)-$i.png"
        $stream = [IO.File]::Create("$Folder/$png")
        try { $encoder.Save($stream) } finally { $stream.Dispose() }
        @{theme=$job.theme; kind=$job.kind; png=$png; rect="$x,$y,$w,$h"}
    }
}
$rows | ConvertTo-Json | Set-Content -Encoding UTF8 "$Folder/layers.json"
