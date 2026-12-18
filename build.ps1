# Builds dist\SelfFrame.exe with the C# compiler that is part of Windows.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $net 'WPF'
$dist = Join-Path $root 'dist'
$icon = Join-Path $root 'src\SelfFrame.ico'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

if (-not (Test-Path $icon)) {
    # Draws the icon: viewfinder corners around a person
    Add-Type -AssemblyName System.Drawing
    $images = foreach ($size in 256, 64, 48, 32, 16) {
        $bmp = New-Object Drawing.Bitmap $size, $size
        $g = [Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = 'AntiAlias'
        $g.ScaleTransform($size / 64, $size / 64)
        $back = New-Object Drawing.Drawing2D.GraphicsPath
        $back.AddArc(0, 0, 28, 28, 180, 90); $back.AddArc(36, 0, 28, 28, 270, 90)
        $back.AddArc(36, 36, 28, 28, 0, 90); $back.AddArc(0, 36, 28, 28, 90, 90); $back.CloseFigure()
        $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(11, 12, 14))), $back)
        $yellow = [Drawing.Color]::FromArgb(255, 200, 61)
        $pen = New-Object Drawing.Pen $yellow, 4
        foreach ($c in @(12, 22, 12, 12, 22, 12), @(42, 12, 52, 12, 52, 22), @(52, 42, 52, 52, 42, 52), @(22, 52, 12, 52, 12, 42)) {
            $pts = [Drawing.PointF[]]@((New-Object Drawing.PointF $c[0], $c[1]), (New-Object Drawing.PointF $c[2], $c[3]), (New-Object Drawing.PointF $c[4], $c[5]))
            $g.DrawLines($pen, $pts)
        }
        $fill = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(242, 239, 232))
        $g.FillEllipse($fill, 25, 19, 14, 14)
        $g.FillPie($fill, 19, 35, 26, 24, 180, 180)
        $g.Dispose()
        $ms = New-Object IO.MemoryStream
        $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
        , @($size, $ms.ToArray())
    }
    $out = New-Object IO.BinaryWriter ([IO.File]::Create($icon))
    $out.Write([uint16]0); $out.Write([uint16]1); $out.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($i in $images) {
        $side = [byte]($i[0] % 256)
        $out.Write($side); $out.Write($side); $out.Write([byte]0); $out.Write([byte]0)
        $out.Write([uint16]1); $out.Write([uint16]32); $out.Write([uint32]$i[1].Length); $out.Write([uint32]$offset)
        $offset += $i[1].Length
    }
    foreach ($i in $images) { $out.Write([byte[]]$i[1]) }
    $out.Dispose()
}

$refs = 'PresentationCore', 'PresentationFramework', 'WindowsBase' | ForEach-Object { "/reference:$wpf\$_.dll" }
& "$net\csc.exe" /nologo /target:winexe /optimize+ /warn:4 /codepage:65001 `
    "/out:$dist\SelfFrame.exe" "/win32manifest:$root\src\app.manifest" "/win32icon:$icon" `
    "/resource:$root\src\Main.xaml,Main.xaml" $refs "/reference:$net\System.Xaml.dll" `
    "/reference:$net\System.Core.dll" "/reference:$net\System.Drawing.dll" "$root\src\SelfFrame.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

# The setup carries SelfFrame.exe inside and doubles as the uninstaller
& "$net\csc.exe" /nologo /target:winexe /optimize+ /warn:4 /codepage:65001 `
    "/out:$dist\SelfFrame-Setup.exe" "/win32manifest:$root\src\setup.manifest" "/win32icon:$icon" `
    "/resource:$root\src\Setup.xaml,Setup.xaml" "/resource:$dist\SelfFrame.exe,SelfFrame.exe" $refs `
    "/reference:$net\System.Xaml.dll" "/reference:$net\System.Core.dll" "/reference:$net\System.ServiceProcess.dll" "$root\src\Setup.cs"
if ($LASTEXITCODE -ne 0) { throw 'Setup build failed' }
foreach ($f in 'SelfFrame.exe', 'SelfFrame-Setup.exe') {
    Write-Output ("Built {0} ({1:N0} KB)" -f $f, ((Get-Item "$dist\$f").Length / 1KB))
}
