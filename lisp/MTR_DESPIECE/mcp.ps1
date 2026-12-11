param([string]$tool,[string]$json='{}',[int]$timeout=600,[string]$img='')
$Mcp='http://localhost:7777/mcp'
$args2=$json | ConvertFrom-Json
$body=@{jsonrpc='2.0';id=1;method='tools/call';params=@{name=$tool;arguments=$args2}} | ConvertTo-Json -Depth 20 -Compress
$r=Invoke-WebRequest $Mcp -Method Post -Body ([Text.Encoding]::UTF8.GetBytes($body)) -ContentType 'application/json; charset=utf-8' -Headers @{Accept='application/json, text/event-stream'} -UseBasicParsing -TimeoutSec $timeout
$t=[Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray())
if($t -match '^event:'){ $t=($t -split "`n" | ?{$_ -like 'data:*'} | %{$_.Substring(5)}) -join '' }
$j=$t | ConvertFrom-Json
if($j.result){ foreach($c in $j.result.content){ if($c.type -eq 'image'){ if($img){[IO.File]::WriteAllBytes($img,[Convert]::FromBase64String($c.data)); "img->$img"} } else { $c.text } } } else { $t }
