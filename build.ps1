$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.Drawing
$ico=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\app.ico"))
$sizes=16,24,32,48,64,128,256
$ico.Write([int16]0);$ico.Write([int16]1);$ico.Write([int16]$sizes.Count)
$offset=6+16*$sizes.Count
$blocks=@()
foreach ($s in $sizes) {
 $im=[System.Drawing.Bitmap]::new($s,$s)
 $g=[System.Drawing.Graphics]::FromImage($im)
 $g.SmoothingMode='AntiAlias'
 $g.ScaleTransform($s/64,$s/64)
 $bg=[System.Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,64,64),[Drawing.Color]::FromArgb(32,97,102),[Drawing.Color]::FromArgb(15,42,56),45)
 $g.FillEllipse($bg,1,1,62,62)
 function Draw-LogoPath($color,[int[]]$coords) {
   $pts=for($i=0;$i -lt $coords.Length;$i+=2){[Drawing.Point]::new($coords[$i],$coords[$i+1])}
   $b=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($color))
   $g.FillPolygon($b,[Drawing.Point[]]$pts);$b.Dispose()
 }
 Draw-LogoPath '#7EF0CB' (14,20,16,18,27,18,31,22,48,22,50,24,50,45,48,47,16,47,14,45)
 Draw-LogoPath '#E6FFF7' (14,46,18,29,20,27,53,27,49,45,47,47,16,47)
 Draw-LogoPath '#145458' (28,31,40,36,27,43,30,37)
 $buf=[IO.MemoryStream]::new();$im.Save($buf,[Drawing.Imaging.ImageFormat]::Png)
 $blocks+=,($buf.ToArray())
 $ico.Write([byte]($s%256));$ico.Write([byte]($s%256));$ico.Write([int16]0);$ico.Write([int16]1);$ico.Write([int16]32)
 $ico.Write([int]$buf.Length);$ico.Write([int]$offset);$offset+=$buf.Length
 $buf.Dispose();$g.Dispose();$im.Dispose();$bg.Dispose()
}
foreach($block in $blocks){$ico.Write([byte[]]$block)}
$ico.Close()
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /win32icon:app.ico /win32manifest:app.manifest /resource:panel.xaml,panel /out:随手开.exe /r:"$fx\WPF\WindowsBase.dll" /r:"$fx\WPF\PresentationCore.dll" /r:"$fx\WPF\PresentationFramework.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.Linq.dll /r:System.Web.Extensions.dll Launcher.cs Quota.cs CodexWindow.cs
if($LASTEXITCODE){throw 'Compilation failed'}
