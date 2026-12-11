param($j)
foreach($q in $j[2]){ $p=@(); foreach($c in @($q[2])){ if($c){ $p+="c$($c[0]):$($c[1])pz/fuera$($c[2])" } }; $o=@(); foreach($c in @($q[3])){ if($c){ $o+="$($c[0])x$($c[1])=$($c[2])" } }
 "$($q[0]) $($q[1]): $($p -join ' ') | solapes: $($o -join ' ')" }
