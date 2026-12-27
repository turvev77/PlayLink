param([Parameter(Mandatory=$true)][string]$Game, [string]$Loader=$Game)
$ErrorActionPreference='Stop'
$managed=Join-Path $Game 'People Playground_Data\Managed'
$core=Join-Path $Loader 'BepInEx\core'
$refs=@('Assembly-CSharp','Facepunch.Steamworks.Win64','UnityEngine','UnityEngine.CoreModule','UnityEngine.InputLegacyModule','UnityEngine.IMGUIModule','UnityEngine.Physics2DModule','UnityEngine.UIModule','UnityEngine.TextRenderingModule','UnityEngine.UI','netstandard') | ForEach-Object { "/r:$managed\$_.dll" }
$refs+="/r:$core\BepInEx.dll"
$refs+="/r:$core\0Harmony.dll"
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:library /optimize+ "/out:$PSScriptRoot\PlayLink.dll" @refs "$PSScriptRoot\Link.cs" "$PSScriptRoot\Panel.cs" "$PSScriptRoot\SteamPipe.cs" "$PSScriptRoot\Travel.cs" "$PSScriptRoot\Rooms.cs" "$PSScriptRoot\Wire.cs" "$PSScriptRoot\World.cs"
if ($LASTEXITCODE) {throw 'Build failed'}


