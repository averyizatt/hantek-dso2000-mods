# Takes an exact screenshot of the Hantek's display over the rear USB cable (needs the console mod).
# On the scope it only reads /dev/fb0; one copy sits in the scope's temporary memory for a moment and is removed.
param([string]$Out,[switch]$NoOpen)
$ErrorActionPreference='Stop'; $W=800; $H=480; $N=$W*$H*2
$dev=Get-PnpDevice -PresentOnly -Class Ports | Where-Object { $_.InstanceId -match 'VID_049F&PID_505E&MI_00' } | Select-Object -First 1
if(-not $dev -or $dev.FriendlyName -notmatch '\((COM\d+)\)'){ Write-Host 'Scope not found. Is it on, and is the rear USB cable connected?'; exit 1 }
$port=$Matches[1]
$p=New-Object IO.Ports.SerialPort $port,115200; $p.DtrEnable=$true; $p.ReadBufferSize=2097152; $p.Encoding=[Text.Encoding]::GetEncoding(28591); try { $p.Open() } catch { Write-Host "The scope's port $port is in use. Is the live view open? Use its Save picture button."; exit 1 }
function Wait-For($re,$sec){ $b=''; $e=(Get-Date).AddSeconds($sec); while((Get-Date) -lt $e){ $b+=$p.ReadExisting(); if($b -match $re){return $b}; Start-Sleep -Milliseconds 20 }; throw "No answer from the scope (got: $b)" }
try {
  $p.Write("`n"); $r=Wait-For '(login: |[#\$] )$' 8
  if($r -match 'login: $'){ $p.Write("root`n"); [void](Wait-For '[#\$] $' 10) }
  $p.Write("stty raw -echo; cat /dev/fb0 > /tmp/.snap; X=`$(sha256sum < /tmp/.snap); gzip -1 -c /tmp/.snap > /tmp/.snapz; rm /tmp/.snap; echo S`"`"UM `$X `$(wc -c < /tmp/.snapz) E`"`"ND; while read i t; do [ `$i = q ] && break; dd if=/tmp/.snapz bs=4096 skip=`$i count=1 2>/dev/null; echo `"<`$i.`$t>#`"; done`n")
  $r=Wait-For 'SUM ([0-9a-f]{64})\s+-?\s*(\d+) END' 15; [void]($r -match 'SUM ([0-9a-f]{64})\s+-?\s*(\d+) END'); $sum=$Matches[1]; $size=[int]$Matches[2]
  Start-Sleep -Milliseconds 100; [void]$p.ReadExisting()
  # small pieces, each one asked for and counted, repeated if any bytes go missing
  $sw=[Diagnostics.Stopwatch]::StartNew(); $C=4096; $z=New-Object byte[] $size; $retry=0
  for($i=0; $i*$C -lt $size; $i++){
    $want=[Math]::Min($C,$size-$i*$C); $ok=$false
    for($t=0; $t -lt 5 -and -not $ok; $t++){
      # each piece is followed by "<n>#" so missing bytes are noticed at once
      $tag="<$i.$t>#"; $p.Write("$i $t`n")
      $m=New-Object IO.MemoryStream; $e=$sw.Elapsed.TotalSeconds+3; $tb=New-Object byte[] 8192; $end=$false
      while(-not $end -and $sw.Elapsed.TotalSeconds -lt $e){
        if($p.BytesToRead){ $k=$p.Read($tb,0,8192); $m.Write($tb,0,$k) } else { Start-Sleep -Milliseconds 1 }
        $L=[int]$m.Length; if($L -ge $tag.Length){ $q=$m.GetBuffer(); $end=([Text.Encoding]::ASCII.GetString($q,[Math]::Max(0,$L-$tag.Length-3),[Math]::Min($L,$tag.Length+3))).Contains($tag) }
      }
      $x=[Text.Encoding]::GetEncoding(28591).GetString($m.ToArray()); $j=$x.LastIndexOf($tag); $st=$j-$want
      # the piece must be exactly the expected length
      if($end -and $st -eq 0){ [Array]::Copy($m.GetBuffer(),$st,$z,$i*$C,$want); $ok=$true } else { $retry++; $why="got $($m.Length) bytes, expected $($want+$tag.Length)"; Start-Sleep -Milliseconds 100; [void]$p.ReadExisting() }
    }
    if(-not $ok){ throw "Piece $i did not arrive complete ($why)" }
  }
  $sec=$sw.Elapsed.TotalSeconds
  $g=New-Object IO.Compression.GZipStream (New-Object IO.MemoryStream (,$z)),([IO.Compression.CompressionMode]::Decompress)
  $o=New-Object IO.MemoryStream; $g.CopyTo($o); $buf=$o.ToArray(); $got=$buf.Length
} finally { try { Start-Sleep -Milliseconds 200; $p.Write("q`n"); Start-Sleep -Milliseconds 150; $p.Write("rm -f /tmp/.snap /tmp/.snapz; stty sane; exit`n"); Start-Sleep -Milliseconds 300 } catch {}; $p.Close() }
$hash=([BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($buf)) -replace '-','').ToLower()
if($got -ne $N -or $hash -ne $sum){ Write-Host "Transfer error: got $got of $N bytes, checksum match: $($hash -eq $sum)"; exit 2 }
Add-Type -AssemblyName System.Drawing
# the scope's panel is wired with red and blue exchanged, so its picture memory is too
Add-Type 'public static class Px { public static void Swap(byte[] f) { for (int i = 0; i < f.Length; i += 2) { int v = f[i] | f[i + 1] << 8; v = (v & 0x07E0) | (v >> 11) | ((v & 31) << 11); f[i] = (byte)v; f[i + 1] = (byte)(v >> 8); } } }'
[Px]::Swap($buf)
$bmp=New-Object Drawing.Bitmap $W,$H,([Drawing.Imaging.PixelFormat]::Format16bppRgb565)
$d=$bmp.LockBits((New-Object Drawing.Rectangle 0,0,$W,$H),'WriteOnly',$bmp.PixelFormat); [Runtime.InteropServices.Marshal]::Copy($buf,0,$d.Scan0,$N); $bmp.UnlockBits($d)
if(-not $Out){ $dir=Join-Path $PSScriptRoot 'screenshots'; [void](New-Item -ItemType Directory -Force $dir); $Out=Join-Path $dir ("scope_{0:yyyy-MM-dd_HHmmss}.png" -f (Get-Date)) }
$bmp.Save($Out,[Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
Write-Host ("Saved {0}  ({1:n2} s, {2} KB sent, {3} pieces repeated, checksum matches)" -f $Out,$sec,[int]($size/1024),$retry)
if(-not $NoOpen){ Invoke-Item $Out }
