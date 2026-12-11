param([string]$folder,[string]$spec)
$s='C:\Users\PC-OS~1\AppData\Local\Temp\claude\s\000184587938\scratchpad'
$f=Get-ChildItem "D:\Drive\04 KITENI\1000 PUENTES V1\SUSTENTOS V0\$folder" -Filter '*_MTR.dwg' | select -First 1
$src=$f.FullName -replace '_MTR\.dwg$','.dwg'
& "$s\prep.ps1" $src | Out-Null
$c=(Get-Content "$s\mtr.lsp" -Raw)+"`n"+(Get-Content "$s\ml.lsp" -Raw)+"`n"+(Get-Content "$s\$spec" -Raw)
$res=& "$s\mcp.ps1" execute_lisp (@{code=$c} | ConvertTo-Json -Compress) -timeout 900
$res | Set-Content "$s\res_$spec.txt" -Encoding utf8
$c='(setq d (vla-get-ActiveDocument (vlax-get-acad-object))) (setq bp (ml_subbox)) (vla-ZoomWindow (vlax-get-acad-object) (vlax-3d-point (car bp) (- (cadr bp) 420) 0) (vlax-3d-point (+ (car bp) 148) (cadr bp) 0)) (vla-Save d) (list (vla-get-Name d) (vla-get-Saved d))'
$c=(Get-Content "$s\mtr.lsp" -Raw)+"`n"+(Get-Content "$s\ml.lsp" -Raw)+"`n"+$c
& "$s\mcp.ps1" execute_lisp (@{code=$c} | ConvertTo-Json -Compress) -timeout 300
& "$s\mcp.ps1" capture_view '{}' -img "$s\ej\b_$spec.png" | Out-Null
$res.Substring(0,[math]::Min(3000,$res.Length))
