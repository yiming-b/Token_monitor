Add-Type -AssemblyName System.Drawing
# Draw the same monochrome mark at native sizes for Windows and macOS.
function Paint-RoundedRect($g,$brush,$x,$y,$w,$h,$r) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    try {
        $d = 2 * $r
        $path.AddArc($x,$y,$d,$d,180,90)
        $path.AddArc(($x+$w-$d),$y,$d,$d,270,90)
        $path.AddArc(($x+$w-$d),($y+$h-$d),$d,$d,0,90)
        $path.AddArc($x,($y+$h-$d),$d,$d,90,90)
        $path.CloseFigure()
        $g.FillPath($brush,$path)
    } finally { $path.Dispose() }
}
function New-MonitorIconBytes([int]$size) {
    $img = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($img)
    $stream = [IO.MemoryStream]::new()
    try {
        $g.SmoothingMode = "AntiAlias"
        $g.ScaleTransform($size/256.0,$size/256.0)
        $g.CompositingMode = "SourceCopy"
        $ink = [Drawing.Brushes]::Black
        $clear = [Drawing.Brushes]::Transparent
        # The openings and letter are transparent. No white background.
        Paint-RoundedRect $g $ink 118 178 20 52 4
        Paint-RoundedRect $g $ink 64 220 128 18 9
        Paint-RoundedRect $g $ink 4 14 248 180 28
        Paint-RoundedRect $g $clear 21 31 214 146 12
        $g.FillEllipse($ink,67,43,122,122)
        Paint-RoundedRect $g $clear 119 78 18 65 5
        Paint-RoundedRect $g $clear 92 68 72 17 5
        $img.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
        return ,$stream.ToArray()
    } finally {
        $stream.Dispose()
        $g.Dispose()
        $img.Dispose()
    }
}

[IO.File]::WriteAllBytes("$PSScriptRoot\..\src\Assets\monitor.png",(New-MonitorIconBytes 1024))
$sizes = @(16,20,24,32,40,48,64,128,256)
$icon = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\..\src\TokenMonitor.ico"))
try {
    $icon.Write([uint16]0)
    $icon.Write([uint16]1)
    $icon.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    $frames = @()
    foreach ($size in $sizes) {
        $frame = New-MonitorIconBytes $size
        $frames += ,$frame
        $icon.Write([byte]($size % 256))
        $icon.Write([byte]($size % 256))
        $icon.Write([uint16]0)
        $icon.Write([uint16]1)
        $icon.Write([uint16]32)
        $icon.Write([int]$frame.Length)
        $icon.Write([int]$offset)
        $offset += $frame.Length
    }
    foreach ($frame in $frames) { $icon.Write([byte[]]$frame) }
} finally { $icon.Dispose() }
