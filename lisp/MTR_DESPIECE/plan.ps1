param([switch]$Run,[string[]]$ForceA=@(),[string[]]$Skip=@())
$s='C:\Users\PC-OS~1\AppData\Local\Temp\claude\s\000184587938\scratchpad'
$code=(Get-Content "$s\info.lsp" -Raw)+"`n(mtr_layinfo)"
$j=((& "$s\mcp.ps1" execute_lisp (@{code=$code} | ConvertTo-Json -Compress))|ConvertFrom-Json).result
$titles=@{}; foreach($t in $j[1]){ if($t[0] -match '^\d+$'){ if(-not $titles[$t[0]]){$titles[$t[0]]=''}; $titles[$t[0]]+=' | '+$t[1] } }
function Find-Box($lay){ $t=([string]$titles[$lay]).ToUpper()
  if($t -match 'ESTRIBO|EST\.' -and $t -match 'ENCOFRADO' -and $t -notmatch 'APOYO'){ return 'SUBC' }
  if($t -match 'ESTRIBO|EST\.' -and $t -match 'ACERO|ARMADURA'){ return 'SUBA' }
  if($t -match 'VISTA GENERAL|ELEVACI.N GENERAL|PLANTA Y ELEVACI|PLANTA - ELEV'){ return 'EXC' }
  if($t -match 'APROXIMACI'){ return 'SUP3' }
  if($t -match 'ENCOFRADO DE LOSA|LOSA-ENCOFRADO|LOSA ENCOFRADO|DISTRIBU|TABLERO|ENCOFRADO'){ return 'SUPC' }
  if($t -match 'ARMADURA|ACERO|VIGA'){ return 'SUPA' }
  if($t -match 'BARANDA|APOYO|DETALLE'){ return 'VAR' }
  return '' }
$items=@()
foreach($v in $j[0]){ if($v[0] -notmatch '^\d+$' -or $v[6] -eq 1 -or $v[6] -ge 200 -or $v[3] -lt 1){continue}; $c=Find-Box $v[0]; if($ForceA -contains $v[0]){$c='SUBA'}; if($Skip -contains $v[0]){$c=''}; if(-not $c){continue}
  if($c -eq 'EXC' -and $v[5] -ne 0){ continue }
  $items+=[pscustomobject]@{Lay=$v[0];Cat=$c;X=$v[1];Y=$v[2];W=$v[3];H=$v[4];Tw=$v[5];S=$v[6]} }
$seen=@{}; $items=@($items | Sort-Object Cat,Lay,@{e={-$_.W*$_.H}} | ? { $k="$($_.Cat)|$($_.X)|$($_.Y)"; if($seen[$k]){$false}else{$seen[$k]=1;$true} })
$mx=($items|?{$_.Cat -like 'SUB*'}|%{$_.X}|sort)[[int](($items|?{$_.Cat -like 'SUB*'}).Count/2)]; $my=($items|?{$_.Cat -like 'SUB*'}|%{$_.Y}|sort)[[int](($items|?{$_.Cat -like 'SUB*'}).Count/2)]; foreach($it in $items){ if($it.Cat -eq 'EXC' -and ([math]::Abs($it.X-$mx) -ge 1500 -or [math]::Abs($it.Y-$my) -ge 1500)){ $it.Cat='SUPA' } }; $items=@($items|?{ $_.Cat -notlike 'SUB*' -and $_.Cat -ne 'EXC' -or ([math]::Abs($_.X-$mx) -lt 1500 -and [math]::Abs($_.Y-$my) -lt 1500) }); $sx=@($items|?{$_.Cat -eq 'SUPA' -or $_.Cat -eq 'SUPC'}); if($sx.Count){ $ux=($sx|%{$_.X}|sort)[[int]($sx.Count/2)]; $uy=($sx|%{$_.Y}|sort)[[int]($sx.Count/2)]; $items=@($items|?{ ($_.Cat -ne 'SUPA' -and $_.Cat -ne 'SUPC') -or ([math]::Abs($_.X-$ux) -lt 1500 -and [math]::Abs($_.Y-$uy) -lt 1500) }) }
"TITLES:"; $titles.Keys | sort | % { $tt="$_ : "+$titles[$_]; $tt.Substring(0,[Math]::Min(90,$tt.Length)) }
$items | ft -AutoSize | Out-String -Width 200
$sub=@($items | ? { $_.Cat -like 'SUB*' -or $_.Cat -eq 'EXC' })
$x0=[math]::Round((($sub|%{$_.X-$_.W/2}) | measure -Minimum).Minimum)
$y0=[math]::Round((($sub|%{$_.Y+$_.H/2}) | measure -Maximum).Maximum)+1060
"X0=$x0 Y0=$y0"
$y00=$y0
foreach($k in 0..8){ $y0=$y00+1000*$k
$chk="(setq ss (ssget `"X`" '((410 . `"Model`")(-4 . `"<NOT`")(0 . `"VIEWPORT`")(-4 . `"NOT>`"))) i 0 n 0) (repeat (sslength ss) (setq o (vlax-ename->vla-object (ssname ss i)) i (1+ i) bb (mtr_bb o)) (if (and bb (< (car (car bb)) $($x0+1610)) (> (car (cadr bb)) $($x0-5)) (< (cadr (car bb)) $($y0+25)) (> (cadr (cadr bb)) $($y0-900))) (setq n (1+ n)))) n"
$n=((& "$s\mcp.ps1" execute_lisp (@{code=(Get-Content "$s\mtr.lsp" -Raw)+"`n"+$chk} | ConvertTo-Json -Compress))|ConvertFrom-Json).result
"try Y0=$y0 -> $n"; if($n -le 3){break} }
"Objects in target region: $n"
$tp=$x0+420; $sb=$x0+568; $sp=$x0+716; $vr=$x0+864
function L($arr){ ($arr | % { "($($_.X) $($_.Y) $($_.W) $($_.H) $($_.Tw) `"$($_.Lay)`")" }) -join ' ' }
$tpi=@($items | ? { $_.Cat -eq 'SUPC' } | sort @{e={-$_.W*$_.H}} | select -First 1)
$lsp=@"
(mtr_tpl $x0.0 $y0.0)
(mtr_box $sb.0 $($y0-105).0 148.0 105.0) (mtr_box $sb.0 $($y0-210).0 148.0 105.0) (mtr_box $sp.0 $($y0-105).0 148.0 105.0) (mtr_box $sp.0 $($y0-210).0 148.0 105.0)
(list
(mtr_pack $tp.0 $y0.0 148.0 "TRAZO, TOPOGRAFIA Y REPLANTEO" '($(L $tpi)))
(mtr_pack $sb.0 $y0.0 148.0 "EXCAVACION Y RELLENO PARA ESTRUCTURAS" '($(L ($items|?{$_.Cat -eq 'EXC'}))))
(mtr_pack $sb.0 $($y0-105).0 148.0 "CONCRETO" '($(L ($items|?{$_.Cat -eq 'SUBC'} | ? { $_.S -le 40 }))))
(mtr_pack $sb.0 $($y0-210).0 148.0 "ACERO" '($(L ($items|?{$_.Cat -eq 'SUBA'}))))
(mtr_pack $sp.0 $y0.0 148.0 "CONCRETO" '($(L ($items|?{$_.Cat -eq 'SUPC'}))))
(mtr_pack $sp.0 $($y0-105).0 148.0 "ACERO" '($(L ($items|?{$_.Cat -eq 'SUPA'}))))
(mtr_pack $sp.0 $($y0-210).0 148.0 "LOSA DE APROXIMACION Y JUNTA" '($(L ($items|?{$_.Cat -eq 'SUP3'}))))
(mtr_pack $vr.0 $y0.0 148.0 "BARANDA, MURO NJ Y APOYOS" '($(L ($items|?{$_.Cat -eq 'VAR'}))))
)
"@
$lsp | Set-Content "$s\build_last.lsp" -Encoding ascii
$lsp
if($Run -and $n -le 3){ & "$s\mcp.ps1" execute_lisp (@{code=(Get-Content "$s\mtr.lsp" -Raw)+"`n"+$lsp;timeout_s=580} | ConvertTo-Json -Compress) -timeout 620 }





