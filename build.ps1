$ErrorActionPreference='Stop'
$g='D:\Steam\steamapps\common\Nuclear Option'
$refs=Get-ChildItem "$g\NuclearOption_Data\Managed\*.dll","$g\BepInEx\core\*.dll" | Where-Object Name -ne '0Harmony20.dll' | ForEach-Object {"-r:$($_.FullName)"}
$src=Get-ChildItem "$PSScriptRoot\src\*.cs"|Where-Object BaseName -NotIn @("MirvWarhead","SlbmMissile","ProjectileCam","DeployableWings")|ForEach-Object FullName
$res=Get-ChildItem "$PSScriptRoot\data" -File|ForEach-Object {"-resource:$($_.FullName),$($_.Name)"}
& dotnet 'C:\Program Files\dotnet\sdk\8.0.427\Roslyn\bincore\csc.dll' -nologo -nostdlib -noconfig -target:library -langversion:latest -optimize+ -unsafe '-nowarn:CS0618,CS0649,CS0169,CS0414' "-out:$PSScriptRoot\bin\Submarine_pack_v1.0.0.dll" @refs @src @res
if($LASTEXITCODE){throw "Compilation failed"}
Get-Item "$PSScriptRoot\bin\Submarine_pack_v1.0.0.dll"|Select-Object Name,Length,LastWriteTime
