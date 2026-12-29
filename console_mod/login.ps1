param([string]$Port,[string]$Out,[string[]]$Cmds)
$p=New-Object IO.Ports.SerialPort $Port,115200; $p.DtrEnable=$true; $p.Open()
function Wait-For($re,$sec){ $b=''; $e=(Get-Date).AddSeconds($sec); while((Get-Date) -lt $e){ $b+=$p.ReadExisting(); if($b -match $re){break}; Start-Sleep -Milliseconds 40 }; $b }
$p.Write("`n"); $r=Wait-For '(login: |[#\$] )$' 6; "first prompt: [$r]"
if($r -match 'login: $'){ $p.Write("root`n"); $r=Wait-For '(assword: |[#\$] )$' 8; "after root: [$r]" }
if($r -notmatch '[#\$] $'){ $p.Close(); 'NO SHELL'; exit 1 }
$all=''; $i=0
foreach($c in $Cmds){ $i++; $p.Write("echo; $c; echo; echo E`"`"ND$i`n"); $all+="##### $c`n"+(Wait-For "(?m)^END$i" 30)+"`n" }
$p.Write("exit`n"); Start-Sleep -Milliseconds 300; $p.Close(); [IO.File]::WriteAllText($Out,$all); $all
