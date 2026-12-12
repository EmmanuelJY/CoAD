param(
  [string]$folder,
  [string]$spec,
  [string]$BaseDir = $env:MTR_BASE_DIR
)
if (-not $BaseDir) { throw "Define -BaseDir o la variable de entorno MTR_BASE_DIR con la carpeta raiz de los puentes." }
$s = $PSScriptRoot
$f = Get-ChildItem (Join-Path $BaseDir $folder) -Filter '*_MTR.dwg' | Select-Object -First 1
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
