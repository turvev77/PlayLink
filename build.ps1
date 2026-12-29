param([Parameter(Mandatory=$true)][string]$Game, [string]$Loader=$Game)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'People Playground_Data\Managed'
$core=Join-Path $Loader 'BepInEx\core'
$refs=@('Assembly-CSharp','Facepunch.Steamworks.Win64','UnityEngine','UnityEngine.CoreModule','UnityEngine.InputLegacyModule','UnityEngine.IMGUIModule','UnityEngine.Physics2DModule','UnityEngine.UIModule','UnityEngine.TextRenderingModule','UnityEngine.AudioModule','UnityEngine.ParticleSystemModule','UnityEngine.AnimationModule','UnityEngine.UI','Unity.TextMeshPro','netstandard') | ForEach-Object { "/r:$managed\$_.dll" }
$refs+="/r:$core\BepInEx.dll"
$refs+="/r:$core\0Harmony.dll"
$files=Get-ChildItem "$PSScriptRoot\*.cs" | Where-Object Name -NotIn "Github.cs","Setup.cs","Package.cs","tests.cs" | ForEach-Object FullName
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:library /optimize+ "/out:$PSScriptRoot\PlayLink.dll" @refs @files
if ($LASTEXITCODE) {throw 'Build failed'}



