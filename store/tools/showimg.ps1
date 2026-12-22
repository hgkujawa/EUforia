param([string]$Out)
Add-Type -AssemblyName System.Drawing
function Avatar($name,$text,$c1,$c2){
  $s=400; $b=New-Object System.Drawing.Bitmap $s,$s; $g=[System.Drawing.Graphics]::FromImage($b); $g.SmoothingMode='AntiAlias'; $g.TextRenderingHint='AntiAliasGridFit'
  $br=New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0,0),(New-Object System.Drawing.Point $s,$s),([System.Drawing.ColorTranslator]::FromHtml($c1)),([System.Drawing.ColorTranslator]::FromHtml($c2))
  $g.FillRectangle($br,0,0,$s,$s)
  $f=New-Object System.Drawing.Font 'Segoe UI Semibold',150; $sf=New-Object System.Drawing.StringFormat; $sf.Alignment='Center'; $sf.LineAlignment='Center'
  $g.DrawString($text,$f,[System.Drawing.Brushes]::White,(New-Object System.Drawing.RectangleF 0,10,$s,$s),$sf)
  $b.Save("$Out\$name.png"); $g.Dispose(); $b.Dispose() }
Avatar 'anna' 'AK' '#2E5BBA' '#6A8FE0'
Avatar 'tomek' 'TW' '#C2410C' '#F59E0B'
Avatar 'lena' 'LH' '#047857' '#34D399'
Avatar 'marta' 'MZ' '#7C3AED' '#C084FC'
Avatar 'jonas' 'JB' '#0E7490' '#22D3EE'
Avatar 'sophie' 'SM' '#BE185D' '#F472B6'
function Scene($name,$w,$h,$sky1,$sky2,$sea1,$sea2){
  $b=New-Object System.Drawing.Bitmap $w,$h; $g=[System.Drawing.Graphics]::FromImage($b); $g.SmoothingMode='AntiAlias'
  $hz=[int]($h*0.62)
  $g.FillRectangle((New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0,0),(New-Object System.Drawing.Point 0,$hz),([System.Drawing.ColorTranslator]::FromHtml($sky1)),([System.Drawing.ColorTranslator]::FromHtml($sky2))),0,0,$w,$hz)
  $sun=[int]($h*0.22); $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(235,255,236,200))),[int]($w*0.62),$hz-[int]($sun*0.7),$sun,$sun)
  $g.FillRectangle((New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0,$hz),(New-Object System.Drawing.Point 0,$h),([System.Drawing.ColorTranslator]::FromHtml($sea1)),([System.Drawing.ColorTranslator]::FromHtml($sea2))),0,$hz,$w,$h-$hz)
  $pen=New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(90,255,230,190)),3
  for($i=1;$i -lt 9;$i++){ $y=$hz+[int]($i*$i*($h-$hz)/90); $x=[int]($w*0.66); $len=[int]($w*(0.04+$i*0.012)); $g.DrawLine($pen,$x-$len,$y,$x+$len+[int]($sun*0.2),$y) }
  $dune=New-Object System.Drawing.Drawing2D.GraphicsPath; $dune.AddBezier(0,[int]($h*0.82),[int]($w*0.2),[int]($h*0.72),[int]($w*0.35),[int]($h*0.95),[int]($w*0.55),$h); $dune.AddLine([int]($w*0.55),$h,0,$h); $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#3B2F2A'))),$dune)
  $b.Save("$Out\$name.jpg",[System.Drawing.Imaging.ImageFormat]::Jpeg); $g.Dispose(); $b.Dispose() }
Scene 'sunset' 1600 1000 '#1E3A8A' '#F97316' '#7C2D12' '#0F172A'
Scene 'banner' 1500 500 '#0B1E4D' '#2E5BBA' '#1E3A8A' '#0B1E4D'
function Card($name){
  $w=1200; $h=630; $b=New-Object System.Drawing.Bitmap $w,$h; $g=[System.Drawing.Graphics]::FromImage($b); $g.SmoothingMode='AntiAlias'; $g.TextRenderingHint='AntiAliasGridFit'
  $g.FillRectangle((New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0,0),(New-Object System.Drawing.Point $w,$h),([System.Drawing.ColorTranslator]::FromHtml('#003399')),([System.Drawing.ColorTranslator]::FromHtml('#1D4ED8'))),0,0,$w,$h)
  $star=New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#FFCC00'))
  for($i=0;$i -lt 12;$i++){ $a=$i*[Math]::PI/6; $g.FillEllipse($star,[int](600+200*[Math]::Cos($a))-14,[int](315+200*[Math]::Sin($a))-14,28,28) }
  $b.Save("$Out\$name.jpg",[System.Drawing.Imaging.ImageFormat]::Jpeg); $g.Dispose(); $b.Dispose() }
Card 'card'
