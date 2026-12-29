$c="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $c /nologo /optimize+ /target:winexe "/out:$PSScriptRoot\..\programs\Play Doom.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\Doom.cs"
"build exit $LASTEXITCODE"
