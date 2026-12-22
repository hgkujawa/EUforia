param([string]$Exe,[string]$OutDir,[string]$Lang,[string]$Show)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public struct RC { public int L, T, R, B; }
public static class WW {
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RC r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RC r, int s);
}
'@
[void][WW]::SetProcessDPIAware()
$A=[System.Windows.Automation.AutomationElement]
$T=@{ pl=@{New='Nowy wpis';Home='Strona g*';Cancel='Anuluj';Com='Komentarze*';Prof='Profil';Text='Szukam polecanych kanałów o Europie ✨ https://eurosky.social/'};
      de=@{New='Neuer Beitrag';Home='Start*';Cancel='Abbrechen';Com='Kommentare*';Prof='Profil';Text='Gute Feeds über Europa gesucht ✨ https://eurosky.social/'};
      en=@{New='New post';Home='Home';Cancel='Cancel';Com='Comments*';Prof='Profile';Text='Looking for good feeds about Europe ✨ https://eurosky.social/'} }[$Lang]
function Fit($h){ $w=New-Object RC; $f=New-Object RC; [void][WW]::GetWindowRect($h,[ref]$w); [void][WW]::DwmGetWindowAttribute($h,9,[ref]$f,16)
  $dx=($w.R-$w.L)-($f.R-$f.L); $dy=($w.B-$w.T)-($f.B-$f.T); [void][WW]::SetWindowPos($h,[IntPtr]::Zero,0,0,1920+$dx,1080+$dy,0x16); Start-Sleep 2 }
function Shot($n){ $w=New-Object RC; $f=New-Object RC; [void][WW]::GetWindowRect($h,[ref]$w); [void][WW]::DwmGetWindowAttribute($h,9,[ref]$f,16)
  $b=New-Object System.Drawing.Bitmap ($w.R-$w.L),($w.B-$w.T); $g=[System.Drawing.Graphics]::FromImage($b); $dc=$g.GetHdc(); [void][WW]::PrintWindow($h,$dc,2); $g.ReleaseHdc($dc); $g.Dispose()
  $c=$b.Clone((New-Object System.Drawing.Rectangle ($f.L-$w.L),($f.T-$w.T),($f.R-$f.L),($f.B-$f.T)),$b.PixelFormat); $c.Save("$OutDir\$Lang-$n.png"); "shot $n $($c.Width)x$($c.Height)"; $c.Dispose(); $b.Dispose() }
function All { $root.FindAll('Descendants',[System.Windows.Automation.Condition]::TrueCondition) }
function Btn($like,$nr=0){ $e=@(All|?{$_.Current.Name -like $like -and $_.Current.ControlType.ProgrammaticName -match 'Button|MenuItem'}); if($e.Count -le $nr){"nicht gefunden: $like"; return}; $e[$nr].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 1500 }
function Menu($n){ $i=@(All|?{$_.Current.Name -like $n -and $_.Current.ControlType.ProgrammaticName -eq 'ControlType.ListItem'})[0]; $i.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 6 }
function Run($extra, [scriptblock]$steps){
  $script:p=Start-Process $Exe -ArgumentList "--demo --background --lang $Lang --showcase `"$Show`" $extra" -PassThru
  try{ for($i=0;$i -lt 40 -and $p.MainWindowHandle -eq 0;$i++){Start-Sleep -Milliseconds 250;$p.Refresh()}; $script:h=$p.MainWindowHandle; Start-Sleep 4
    Fit $h; Start-Sleep 5; $script:root=$A::FromHandle($h); & $steps; "alive: $(-not $p.HasExited)"
  } finally { if(-not $p.HasExited){Stop-Process -Id $p.Id} } }
Run '' {
  Shot 1-timeline
  Btn $T.New; Start-Sleep 4
  $b=@(All|?{$_.Current.ControlType.ProgrammaticName -eq 'ControlType.Edit'} | ?{ $_.Current.Name -eq $T.New }); "edits: $($b.Count)"
  if($b.Count -eq 0){ All|?{$_.Current.ControlType.ProgrammaticName -eq 'ControlType.Edit'}|%{ "edit: $($_.Current.Name)" } } else {
    $b[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($T.Text); Start-Sleep 9; Shot 4-compose }
}
Run '--thread at://did:plc:showmarta/app.bsky.feed.post/show1' { Start-Sleep 3; Shot 2-comments }
Run '--profile did:plc:ooensn4mr5mhznzypvxelfa3' { Start-Sleep 3; Shot 3-profile }
