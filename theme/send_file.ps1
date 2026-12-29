param([string]$Port,[string]$File,[string]$Dest)
# copies a file to the scope's temporary memory over the serial login, in checked pieces
$p=New-Object IO.Ports.SerialPort $Port,115200; $p.DtrEnable=$true; $p.WriteTimeout=8000; $p.Open()
function Wait-For($re,$sec){ $b=''; $e=(Get-Date).AddSeconds($sec); while((Get-Date) -lt $e){ $b+=$p.ReadExisting(); if($b -match $re){break}; Start-Sleep -Milliseconds 10 }; $b }
$p.Write("`n"); $r=Wait-For '(login: |[#\$] )$' 6
if($r -match 'login: $'){ $p.Write("root`n"); $r=Wait-For '[#\$] $' 8 }
if($r -notmatch '[#\$] $'){ $p.Close(); 'NO SHELL'; exit 1 }
$raw=[IO.File]::ReadAllBytes($File); $want=(Get-FileHash $File -Algorithm SHA256).Hash.ToLower()
$b64=[Convert]::ToBase64String($raw); $lines=@("begin-base64 644 x"); for($i=0;$i -lt $b64.Length;$i+=76){ $lines+=$b64.Substring($i,[Math]::Min(76,$b64.Length-$i)) }; $lines+='===='
$p.Write(": > $Dest.uu; echo E`"`"ND`n"); [void](Wait-For '(?m)^END' 5)
$sent=0; $bad=0
for($i=0;$i -lt $lines.Count;$i+=36){
  $part=($lines[$i..([Math]::Min($i+35,$lines.Count-1))] -join "`n")+"`n"; $sum=$sent+$part.Length; $ok=$false
  for($try=0;$try -lt 4 -and -not $ok;$try++){
    $p.Write("stty -echo; echo G`"`"O; cat > $Dest.p; stty echo; echo L`"`"EN `$(md5sum < $Dest.p)`n"); [void](Wait-For '(?m)^GO' 5)
    $p.Write($part); $p.Write([string][char]4); $a=Wait-For '(?m)^LEN \w{32}' 8
    $m=[BitConverter]::ToString([Security.Cryptography.MD5]::Create().ComputeHash([Text.Encoding]::ASCII.GetBytes($part))).Replace('-','').ToLower()
    if($a -match "LEN $m"){ $ok=$true } else { $bad++ ; [void](Wait-For 'zzz' 0.5) }
  }
  if(-not $ok){ $p.Close(); "PIECE FAILED at line $i : $a"; exit 1 }
  $p.Write("cat $Dest.p >> $Dest.uu; echo E`"`"ND`n"); [void](Wait-For '(?m)^END' 5); $sent=$sum
}
$p.Write("uudecode -o $Dest $Dest.uu; rm -f $Dest.uu $Dest.p; echo S`"`"HA `$(sha256sum < $Dest)`n"); $a=Wait-For '(?m)^SHA \w{64}' 15
$p.Write("exit`n"); Start-Sleep -Milliseconds 300; $p.Close()
"retries: $bad"; if($a -match "SHA $want"){ "COPIED AND VERIFIED $want" } else { "MISMATCH: $a"; exit 1 }
