param([string]$Sub,[string]$Nom,[string]$Ks,[int]$Cols=3,[int]$W=640,[string]$Out)
Add-Type -AssemblyName System.Drawing
$u=$PSScriptRoot; $L=$Ks.Split(','); $im=@(); foreach($k in $L){ $im+=[Drawing.Image]::FromFile("$u\${Sub}_$k.png\$Nom.png") }
$hs=$im | % { [int]($W*$_.Height/$_.Width) }; $H=($hs | Measure-Object -Maximum).Maximum+22; $rows=[Math]::Ceiling($L.Count/$Cols)
$b=New-Object Drawing.Bitmap ($W*$Cols),($H*$rows); $g=[Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::White); $g.InterpolationMode='HighQualityBicubic'; $f=New-Object Drawing.Font 'Arial',12
for($i=0;$i -lt $L.Count;$i++){ $x=($i%$Cols)*$W; $y=[Math]::Floor($i/$Cols)*$H; $g.DrawString($L[$i],$f,[Drawing.Brushes]::Red,$x+4,$y+1); $g.DrawImage($im[$i],$x,$y+22,$W-8,$hs[$i]) }
$b.Save("$u\$Out.png"); $im | % { $_.Dispose() }; "$u\$Out.png"
