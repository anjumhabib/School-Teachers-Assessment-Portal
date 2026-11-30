$nodeDir = "C:\Program Files\nodejs"
$env:Path = "$nodeDir;$env:Path"
Set-Location -Path $PSScriptRoot
& "$nodeDir\npm.cmd" run build
