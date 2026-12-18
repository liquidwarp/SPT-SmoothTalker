#Requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$SPTPath,
    [Parameter(Mandatory)][string]$ClientAssembly
)

$ErrorActionPreference = 'Stop'
$flags = [Reflection.BindingFlags]'Instance, Static, Public, NonPublic, DeclaredOnly'
foreach ($dll in @(
    'EscapeFromTarkov_Data\Managed\netstandard.dll', 'EscapeFromTarkov_Data\Managed\UnityEngine.dll',
    'EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll', 'BepInEx\core\0Harmony.dll',
    'BepInEx\core\BepInEx.dll', 'BepInEx\plugins\spt\spt-reflection.dll'
)) {
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $SPTPath $dll))
}
$mod = [Reflection.Assembly]::LoadFrom($ClientAssembly)
if ($mod.GetReferencedAssemblies().Name -match '^Fika') { throw 'Unexpected hard dependency on Fika' }
$patches = $mod.GetTypes() | Where-Object { $_.BaseType -eq [SPT.Reflection.Patching.ModulePatch] }

function Assert-Patch([string]$name, [type]$type, [string]$method, [string[]]$hooks = @('Postfix')) {
    $patch = $patches | Where-Object Name -CEQ $name
    $instance = [Activator]::CreateInstance($patch, $true)
    $target = $patch.GetMethod('GetTargetMethod', $flags).Invoke($instance, $null)
    if (!$target -or $target.DeclaringType -ne $type -or $target.Name -cne $method -or $target.ContainsGenericParameters) {
        throw "$name resolved '$target' instead of $type.$method"
    }
    foreach ($hook in $hooks) {
        $handler = $patch.GetMethod($hook, $flags)
        if (!$handler.IsStatic -or $handler.CustomAttributes.AttributeType.Name -notcontains "Patch$($hook)Attribute") {
            throw "Missing $name $hook hook"
        }
        foreach ($arg in $handler.GetParameters()) {
            $sourceType = switch ($arg.Name) {
                '__instance' { $type }
                '____player' { $type.GetField('_player', $flags).FieldType }
                default { ($target.GetParameters() | Where-Object Name -CEQ $arg.Name).ParameterType }
            }
            if (!$sourceType -or !$arg.ParameterType.IsAssignableFrom($sourceType)) {
                throw "Cannot bind $name $hook argument '$arg' to $target"
            }
        }
    }
    Write-Output "PASS  $name -> $($type.Name).$method ($($hooks -join ', '))"
}

# Keep BepInEx initialization away from the actual client configuration.
$config = [IO.Path]::GetTempFileName()
try {
    [BepInEx.Paths].GetProperty('BepInExConfigPath').SetValue($null, $config)
    $compat = $mod.GetType('SmoothTalker.Compat.FikaCompat', $true)
    $init = $compat.GetMethod('Init', $flags)
    if ($init.Invoke($null, $null)) { throw 'Enabled Fika integration without Fika' }
    Write-Output 'PASS  Loaded without Fika'

    Assert-Patch ShotFiredPatch ([EFT.Player+FirearmController]) InitiateShot
    Assert-Patch OnKillPatch ([EFT.Player]) OnBeenKilledByAggressor
    Assert-Patch ReloadPatch ([EFT.Player+FirearmController]) ReloadMag
    Assert-Patch DryShotPatch ([EFT.Player+FirearmController]) DryShot
    Assert-Patch GrenadeHighThrowPatch ([EFT.Player+GrenadeHandsController]) HighThrow
    Assert-Patch GrenadeLowThrowPatch ([EFT.Player+GrenadeHandsController]) LowThrow
    Assert-Patch ShotAtPatch ([FlyingBulletSoundPlayer]) PlaySound

    $fikaPath = Join-Path $SPTPath 'BepInEx\plugins\Fika\Fika.Core.dll'
    if (!(Test-Path -LiteralPath $fikaPath -PathType Leaf)) {
        Write-Output 'SKIP  Fika is not installed'
        return
    }
    $fika = [Reflection.Assembly]::LoadFrom($fikaPath)
    [BepInEx.Bootstrap.Chainloader]::PluginInfos.Add('com.fika.core', [BepInEx.PluginInfo]::new())
    if (!$init.Invoke($null, $null)) { throw 'Failed to detect Fika' }
    Assert-Patch FikaReloadPatch ($fika.GetType('Fika.Core.Main.ClientClasses.HandsControllers.FikaClientFirearmController', $true)) ReloadMag
    Assert-Patch ReceivePingPatch ($fika.GetType('Fika.Core.Main.Factories.PingFactory', $true)) ReceivePing
    foreach ($side in 'Client', 'Server') {
        $sender = $fika.GetType("Fika.Core.Main.PacketHandlers.$($side)PacketSender", $true)
        Assert-Patch "$($side)SendPingPatch" $sender SendPing Prefix,Postfix
        if ($sender.GetField('_lastPingTime', $flags).FieldType -ne [DateTime] -or
            ![EFT.Player].IsAssignableFrom($sender.GetField('_player', $flags).FieldType)) {
            throw "Unexpected ping fields on $sender"
        }
    }
} finally {
    [IO.File]::Delete($config)
}
