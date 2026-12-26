using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using EFT;
using Il2CppInterop.Common;
using NUnit.Framework;
using SmoothTalker.Compat;
using SmoothTalker.Patches;
using SPTushonka.Reflection.Patching;
using Firearm = EFT.Player.FirearmController;
using GrenadeHands = EFT.Player.BaseGrenadeHandsController;
using Reload = EFT.Player.FirearmController.BaseReloadOperation;

namespace SmoothTalker.Tests;

public sealed class ClientCompatibilityTests
{
    private static readonly Assembly PluginAssembly = typeof(VoicePlayback).Assembly;
    private static readonly string BepInEx = Path.Combine((string)AppContext.GetData("SPTPath"), "BepInEx");
    private readonly AssemblyLoadContext _context = AssemblyLoadContext.GetLoadContext(PluginAssembly);

    private static readonly Type Prefix = typeof(PatchPrefixAttribute);
    private static readonly Type Postfix = typeof(PatchPostfixAttribute);
    private static readonly (Type Patch, Type Owner, string Method, Type Hook)[] GameHooks =
    [
        (typeof(ShotFiredPatch), typeof(Firearm), nameof(Firearm.InitiateShot), Prefix),
        (typeof(RocketShotPatch), typeof(Firearm), nameof(Firearm.LaunchRocketShot), Prefix),
        (typeof(FlareShotPatch), typeof(Firearm), nameof(Firearm.LaunchFlareGunShot), Prefix),
        (typeof(OnKillPatch), typeof(BaseStatisticsManager), nameof(BaseStatisticsManager.OnEnemyKill), Postfix),
        (typeof(ReloadPatch), typeof(Reload), nameof(Reload.Start), Postfix),
        (typeof(DryShotPatch), typeof(Firearm), nameof(Firearm.DryShot), Postfix),
        (typeof(GrenadeThrowPatch), typeof(GrenadeHands), nameof(GrenadeHands.CreateAndRegisterGrenade), Postfix),
        (typeof(ShotAtPatch), typeof(FlyingBulletSoundPlayer), nameof(FlyingBulletSoundPlayer.PlaySound), Postfix)
    ];

    private const string Factory = "Fika.Core.Main.Factories.PingFactory";
    private const string Senders = "Fika.Core.Main.PacketHandlers.";
    private static readonly (Type Patch, string Owner, string Method, Type Hook)[] FikaHooks =
    [
        (typeof(PlayerPingPatch), Factory + "+PlayerPing", "Initialize", Postfix),
        (typeof(ReceivePingPatch), Factory, "ReceivePing", Postfix),
        (typeof(ClientSendPingPatch), Senders + "ClientPacketSender", "SendPing", Prefix),
        (typeof(ServerSendPingPatch), Senders + "ServerPacketSender", "SendPing", Prefix)
    ];

    [OneTimeSetUp]
    public void UseInstalledAssemblies() => _context.Resolving += Resolve;

    [OneTimeTearDown]
    public void ReleaseResolver() => _context.Resolving -= Resolve;

    private static Assembly Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        foreach (string folder in new[] { "core", "interop", @"plugins\sptushonka" })
        {
            string path = Path.Combine(BepInEx, folder, name.Name + ".dll");
            if (File.Exists(path))
                return context.LoadFromAssemblyPath(path);
        }
        return null;
    }

    [Test]
    public void KillTimerCanBeConstructedForAnInjectedComponent()
    {
        var timer = typeof(Voicelines).GetNestedType("KillTimer", BindingFlags.NonPublic);
        Assert.That(timer.BaseType, Is.EqualTo(typeof(UnityEngine.MonoBehaviour)));
        Assert.That(timer.GetConstructor([typeof(IntPtr)]), Is.Not.Null);
    }

    [Test]
    public void OnlyGamePatchesAreAutomatic()
    {
        Assert.That(PluginAssembly.GetReferencedAssemblies().Any(a => a.Name.StartsWith("Fika")), Is.False);
        var patches = PluginAssembly.GetTypes().Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(ModulePatch))).ToArray();
        var optional = FikaHooks.Select(h => h.Patch).ToArray();
        Assert.That(patches, Is.EquivalentTo(GameHooks.Select(h => h.Patch).Concat(optional)));
        foreach (var patch in patches)
        {
            Assert.That(patch.GetConstructor(Type.EmptyTypes), Is.Not.Null, patch.Name);
            Assert.That(patch.IsDefined(typeof(IgnoreAutoPatchAttribute), false), Is.EqualTo(optional.Contains(patch)), patch.Name);
        }
    }

    private static IEnumerable<TestCaseData> GameCases => GameHooks.Select(h =>
        new TestCaseData(h.Patch, h.Owner, h.Method, h.Hook).SetName($"{{m}}({h.Patch.Name})"));

    [TestCaseSource(nameof(GameCases))]
    public void GameHookBindsToNativeMethod(Type patch, Type owner, string name, Type hook)
    {
        var method = CheckHook(patch, owner, name, hook);
        Assert.That(Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(method), Is.Not.Null);
        if (patch == typeof(ReloadPatch))
            Assert.That(method.GetParameters().Select(p => p.ParameterType.FullName), Is.EqualTo(new[] { "Comfort.Common.Callback" }));
    }

    [Test]
    public void MissingCoopHandlerDisablesHooksWithoutFallingBackToSolo()
    {
        Assert.That(FikaCompat.Init(PluginAssembly), Is.False);
        var fika = FikaCompat.Create();
        Assert.That(fika, Is.Not.Null);
        Assert.That(fika.IsNonHumanPlayer(42), Is.False);
        Assert.That(fika.HasLivingTeammate(), Is.False);
    }

    [Test]
    public void TutorialUsesSoloRulesOnlyForThatRaid()
    {
        // The real FikaBackendUtils static initializer requires the IL2CPP runtime.
        Assert.That(FikaCompat.Init(typeof(Fika.Core.Main.Utils.FikaBackendUtils).Assembly), Is.False);
        try
        {
            Fika.Core.Main.Utils.FikaBackendUtils.IsTutorial = true;
            Assert.That(FikaCompat.Create(), Is.Null);
        }
        finally
        {
            Fika.Core.Main.Utils.FikaBackendUtils.IsTutorial = false;
        }
        Assert.That(FikaCompat.Create(), Is.Not.Null);
    }

    [Test]
    public void InstalledFikaHooksBind()
    {
        string path = Directory.EnumerateFiles(Path.Combine(BepInEx, "plugins"), "Fika.Core.dll", SearchOption.AllDirectories)
            .SingleOrDefault();
        if (path == null)
            Assert.Ignore("Fika is not installed.");

        var assembly = _context.LoadFromAssemblyPath(path);
        var backend = assembly.GetType("Fika.Core.Main.Utils.FikaBackendUtils", true);
        var tutorial = backend.GetProperty("IsTutorial", BindingFlags.Public | BindingFlags.Static);
        Assert.That(tutorial?.GetGetMethod()?.ReturnType, Is.EqualTo(typeof(bool)));
        var stats = assembly.GetType("Fika.Core.Main.ClientClasses.ClientStatisticsManager", true);
        Assert.That(stats.GetMethod(nameof(BaseStatisticsManager.OnEnemyKill)).DeclaringType, Is.EqualTo(typeof(BaseStatisticsManager)));
        Assert.That(FikaCompat.Init(assembly), Is.True);
        foreach (var (patch, owner, method, hook) in FikaHooks)
            CheckHook(patch, assembly.GetType(owner, true), method, hook);
    }

    private static MethodInfo CheckHook(Type patch, Type owner, string name, Type hookAttribute)
    {
        // Skip ModulePatch construction. Harmony detours require a running client.
        var lookup = patch.GetMethod("GetTargetMethod", BindingFlags.NonPublic | BindingFlags.Instance);
        var method = (MethodInfo)lookup.Invoke(RuntimeHelpers.GetUninitializedObject(patch), null);
        Assert.That(method, Is.Not.Null, patch.Name);
        Assert.That(method.DeclaringType, Is.EqualTo(owner));
        Assert.That(method.Name, Is.EqualTo(name));
        Assert.That(method.IsAbstract || method.IsGenericMethod || method.DeclaringType.IsGenericType, Is.False);
        var hook = patch.GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .SingleOrDefault(m => m.IsDefined(hookAttribute, false));
        Assert.That(hook, Is.Not.Null, $"{patch.Name} needs a {hookAttribute.Name} hook.");
        foreach (var argument in hook.GetParameters())
        {
            var source = argument.Name switch
            {
                "__instance" when !method.IsStatic => method.DeclaringType,
                "__result" => method.ReturnType,
                "____player" => method.DeclaringType.GetField("_player", BindingFlags.Instance | BindingFlags.NonPublic)?.FieldType,
                "____lastPingTime" => method.DeclaringType.GetField("_lastPingTime", BindingFlags.Instance | BindingFlags.NonPublic)?.FieldType.MakeByRefType(),
                _ => method.GetParameters().SingleOrDefault(p => p.Name == argument.Name)?.ParameterType
            };
            Assert.That(argument.ParameterType.IsAssignableFrom(source), Is.True, $"{patch.Name}.{argument.Name}");
        }
        return method;
    }
}
