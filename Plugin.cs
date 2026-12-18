using BepInEx;
using BepInEx.Logging;
using SmoothTalker.Compat;
using SmoothTalker.Patches;

namespace SmoothTalker;

[BepInPlugin(MyModInfo.MOD_GUID, MyModInfo.MOD_NAME, MyModInfo.MOD_VERSION)]
[BepInDependency("com.SPT.custom", MyModInfo.CLIENT_SPT_VERSION)]
[BepInDependency(FikaCompat.Guid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static Plugin Instance { get; private set; }
    internal static ManualLogSource LogSource { get; private set; }

    private void Awake()
    {
        Instance = this;
        LogSource = Logger;
        Settings.Init(Config);

        new ShotFiredPatch().Enable();
        new OnKillPatch().Enable();
        new ReloadPatch().Enable();
        new DryShotPatch().Enable();
        new GrenadeHighThrowPatch().Enable();
        new GrenadeLowThrowPatch().Enable();
        new ShotAtPatch().Enable();

        if (FikaCompat.Init())
        {
            new FikaReloadPatch().Enable();
            new ReceivePingPatch().Enable();
            new ClientSendPingPatch().Enable();
            new ServerSendPingPatch().Enable();
        }
    }
}
