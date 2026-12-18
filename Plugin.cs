using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SmoothTalker.Compat;
using SPTushonka.Reflection.Patching;

namespace SmoothTalker;

[BepInPlugin(MyModInfo.MOD_GUID, MyModInfo.MOD_NAME, MyModInfo.MOD_VERSION)]
[BepInDependency("com.sptushonka.custom", MyModInfo.CLIENT_SPT_VERSION)]
[BepInDependency(FikaCompat.Guid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    internal static ManualLogSource LogSource { get; private set; }

    public override void Load()
    {
        LogSource = Log;
        Settings.Init(Config);

        new PatchManager(this, autoPatch: true).EnablePatches();

        if (!IL2CPPChainloader.Instance.Plugins.TryGetValue(FikaCompat.Guid, out var fika)
            || fika.Instance == null || !FikaCompat.Init(fika.Instance.GetType().Assembly))
            return;

        if (FikaCompat.PlayerPing != null)
            new PlayerPingPatch().Enable();

        if (FikaCompat.ReceivePing != null)
        {
            new ReceivePingPatch().Enable();
            new ClientSendPingPatch().Enable();
            new ServerSendPingPatch().Enable();
        }
    }
}
