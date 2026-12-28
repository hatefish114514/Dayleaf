Set-Location $PSScriptRoot
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /target:winexe /win32icon:leaf.ico /out:Dayleaf.exe Leaf.cs
if($LASTEXITCODE){throw 'Build failed'}
