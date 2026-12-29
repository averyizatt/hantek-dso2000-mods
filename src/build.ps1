$c="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $c /nologo /optimize+ /target:winexe "/out:$PSScriptRoot\..\programs\Scope live view.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\LiveView.cs" "$PSScriptRoot\Remote.cs" "$PSScriptRoot\Controls.cs" "$PSScriptRoot\RemoteTest.cs" "$PSScriptRoot\Shapes.cs" "$PSScriptRoot\Response.cs"
"build exit $LASTEXITCODE"
