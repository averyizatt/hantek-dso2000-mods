$c="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $c /nologo /optimize+ /target:winexe "/out:$PSScriptRoot\..\programs\Learn scope buttons.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\LearnButtons.cs"
"build exit $LASTEXITCODE"
