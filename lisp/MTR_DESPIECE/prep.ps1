param([string]$src)
$s='C:\Users\PC-OS~1\AppData\Local\Temp\claude\s\000184587938\scratchpad'
function Copy-Shared($a,$b){ $in=[IO.File]::Open($a,'Open','Read','ReadWrite'); try { $o=[IO.File]::Create($b); try { $in.CopyTo($o) } finally { $o.Close() } } finally { $in.Close() } }
$dst=[IO.Path]::Combine([IO.Path]::GetDirectoryName($src),[IO.Path]::GetFileNameWithoutExtension($src)+'_MTR.dwg')
if(-not (Test-Path $dst)){ Copy-Shared $src $dst }
$acad=[Runtime.InteropServices.Marshal]::GetActiveObject("AutoCAD.Application.26")
foreach($d in @($acad.Documents)){ if($d.FullName -like "*_MTR.dwg" -and $d.FullName -ne $dst){ try{$d.Close($true)}catch{} } }
$doc=$null; foreach($d in @($acad.Documents)){ if($d.FullName -eq $dst){$doc=$d} }
if(-not $doc){ for($t=0;$t -lt 60 -and -not $doc;$t++){ try { $doc=$acad.Documents.Open($dst) } catch { Start-Sleep 1 } } }
Start-Sleep 3; $doc.Activate(); Start-Sleep 2
& "$s\mcp.ps1" system_variables '{"set":{"CTAB":"Model"}}' | Out-Null
$code=(Get-Content "$s\info.lsp" -Raw)+"`n(mtr_layinfo)"
$r=& "$s\mcp.ps1" execute_lisp (@{code=$code} | ConvertTo-Json -Compress)
$j=($r|ConvertFrom-Json).result
"DST=$dst"
"VPS:"; $j[0] | ? { $_[6] -ne 1 } | % { $_ -join ' ' }
"TITLES:"; $j[1] | ? { $_[1].Length -lt 60 } | group {$_[0]} | % { "$($_.Name): " + (($_.Group | % {$_[1]}) -join ' | ') }
