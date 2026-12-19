#Requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$SPTPath,
    [Parameter(Mandatory)][string]$ClientAssembly
)

$ErrorActionPreference = 'Stop'
$flags = [Reflection.BindingFlags]'Instance, Static, Public, NonPublic, DeclaredOnly'
foreach ($dll in @(
    'EscapeFromTarkov_Data\Managed\netstandard.dll', 'EscapeFromTarkov_Data\Managed\UnityEngine.dll',
    'EscapeFromTarkov_Data\Managed\Comfort.dll',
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
    if (!$target -or $target.DeclaringType -ne $type -or $target.Name -cne $method -or $target.ContainsGenericParameters -or $target.IsAbstract) {
        throw "$name resolved '$target' instead of $type.$method"
    }
    if ($name -eq 'ReloadPatch' -and ($target.GetParameters().ParameterType.FullName -join ',') -ne 'Comfort.Common.Callback') {
        throw "Unexpected reload overload: $target"
    }
    foreach ($hook in $hooks) {
        $handler = $patch.GetMethod($hook, $flags)
        if (!$handler.IsStatic -or $handler.CustomAttributes.AttributeType.Name -notcontains "Patch$($hook)Attribute") {
            throw "Missing $name $hook hook"
        }
        foreach ($arg in $handler.GetParameters()) {
            $sourceType = switch ($arg.Name) {
                '__instance' { $type }
                '__result' { $target.ReturnType }
                '____player' { $type.GetField('_player', $flags).FieldType }
                '____lastPingTime' { $type.GetField('_lastPingTime', $flags).FieldType.MakeByRefType() }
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
    $mod.GetType('SmoothTalker.Plugin').GetProperty('LogSource', $flags).SetValue($null, [BepInEx.Logging.ManualLogSource]::new('SmoothTalker.Tests'))
    $init = $compat.GetMethod('Init', $flags)
    if ($init.Invoke($null, $null)) { throw 'Enabled Fika integration without Fika' }
    Write-Output 'PASS  Loaded without Fika'

    Assert-Patch ShotFiredPatch ([EFT.Player+FirearmController]) InitiateShot Prefix
    Assert-Patch OnKillPatch ([EFT.BaseStatisticsManager]) OnEnemyKill
    Assert-Patch ReloadPatch ([EFT.Player+FirearmController+BaseReloadOperation]) Start
    Assert-Patch DryShotPatch ([EFT.Player+FirearmController]) DryShot
    Assert-Patch GrenadeThrowPatch ([EFT.Player+BaseGrenadeHandsController]) CreateAndRegisterGrenade
    Assert-Patch ShotAtPatch ([FlyingBulletSoundPlayer]) PlaySound

    $fikaPath = Join-Path $SPTPath 'BepInEx\plugins\Fika\Fika.Core.dll'
    if (!(Test-Path -LiteralPath $fikaPath -PathType Leaf)) {
        Write-Output 'SKIP  Fika is not installed'
        return
    }
    [BepInEx.Bootstrap.Chainloader]::PluginInfos.Add('com.fika.core', [BepInEx.PluginInfo]::new())
    # Simulate an installed version whose player API cannot be resolved.
    if ($init.Invoke($null, $null)) { throw 'Enabled hooks without the Fika API' }
    $unavailable = $compat.GetMethod('Create', $flags).Invoke($null, $null)
    if (!$unavailable -or $compat.GetMethod('IsNonHumanPlayer', $flags).Invoke($unavailable, @('unknown'))) {
        throw 'Treated an unavailable Fika player list as a solo raid'
    }
    Write-Output 'PASS  Unavailable Fika player list blocks enemy callouts'

    $fika = [Reflection.Assembly]::LoadFrom($fikaPath)
    if (!$init.Invoke($null, $null)) { throw 'Failed to detect Fika' }
    $stats = $fika.GetType('Fika.Core.Main.ClientClasses.ClientStatisticsManager', $true)
    if ($stats.GetMethod('OnEnemyKill').DeclaringType -ne [EFT.BaseStatisticsManager]) { throw 'Fika changed kill handling' }
    if (!$compat.GetProperty('PlayerPing', $flags).GetValue($null)) { throw 'Fika spotting is disabled' }
    if (!$compat.GetProperty('ReceivePing', $flags).GetValue($null)) { throw 'Fika confirmation is disabled' }
    Assert-Patch PlayerPingPatch ($fika.GetType('Fika.Core.Main.Factories.PingFactory+PlayerPing', $true)) Initialize
    Assert-Patch ReceivePingPatch ($fika.GetType('Fika.Core.Main.Factories.PingFactory', $true)) ReceivePing
    foreach ($side in 'Client', 'Server') {
        $sender = $fika.GetType("Fika.Core.Main.PacketHandlers.$($side)PacketSender", $true)
        Assert-Patch "$($side)SendPingPatch" $sender SendPing Prefix
    }
} finally {
    [IO.File]::Delete($config)
}
