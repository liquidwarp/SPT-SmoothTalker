using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace SmoothTalker.Compat;

internal class FikaCompat
{
    internal const string Guid = "com.fika.core";

    private static bool _installed;
    private static Func<bool> _isTutorial;
    private static MethodInfo _tryGetCoopHandler;
    private static PropertyInfo _humanPlayers;
    private static FieldInfo _rangeField;
    private static FieldInfo _maskField;
    private static int? _pingRange;
    private static int? _pingMask;
    private static PropertyInfo _cameraActive;

    internal static MethodInfo PlayerPing { get; private set; }
    internal static MethodInfo ReceivePing { get; private set; }
    internal static MethodInfo ClientSendPing { get; private set; }
    internal static MethodInfo ServerSendPing { get; private set; }

    internal static bool Init(Assembly assembly)
    {
        // The loader found Fika. An unavailable player API must not look like a solo raid.
        _installed = true;
        var tutorial = assembly?.GetType("Fika.Core.Main.Utils.FikaBackendUtils")
            ?.GetProperty("IsTutorial", BindingFlags.Public | BindingFlags.Static)?.GetGetMethod();
        _isTutorial = tutorial?.ReturnType == typeof(bool) ? tutorial.CreateDelegate<Func<bool>>() : null;

        var handler = assembly?.GetType("Fika.Core.Main.Components.CoopHandler");
        var lookup = handler?.GetMethod("TryGetCoopHandler", BindingFlags.Public | BindingFlags.Static,
            null, [handler.MakeByRefType()], null);
        var humans = handler?.GetProperty("HumanPlayers", BindingFlags.Public | BindingFlags.Instance);
        if (lookup?.ReturnType != typeof(bool) || !lookup.GetParameters()[0].IsOut
            || humans?.GetMethod == null || !typeof(IReadOnlyList<Player>).IsAssignableFrom(humans.PropertyType))
        {
            _tryGetCoopHandler = null;
            Plugin.LogSource?.LogWarning("Fika player list unavailable. Ping hooks and co-op Shot At are disabled.");
            return false;
        }

        _tryGetCoopHandler = lookup;
        _humanPlayers = humans;

        var factory = assembly.GetType("Fika.Core.Main.Factories.PingFactory");
        var marker = factory?.GetNestedType("PlayerPing");
        PlayerPing = marker?.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
            null, [typeof(Vector3).MakeByRefType(), typeof(object), typeof(Color)], null);
        if (PlayerPing?.ReturnType != typeof(void) || PlayerPing.GetParameters()[1].Name != "userObject")
        {
            PlayerPing = null;
            Plugin.LogSource?.LogWarning("Fika PlayerPing.Initialize changed. Enemy spotting is disabled.");
        }

        if (!ResolveConfirmation(assembly, factory))
        {
            ReceivePing = null;
            Plugin.LogSource?.LogWarning("Fika ping API changed. Ping confirmation is disabled.");
        }
        return true;
    }

    private static bool ResolveConfirmation(Assembly assembly, Type factory)
    {
        var pingType = factory?.GetNestedType("EPingType");
        if (pingType == null)
            return false;

        ReceivePing = factory.GetMethod("ReceivePing", BindingFlags.Public | BindingFlags.Static,
            null, [typeof(Vector3), pingType, typeof(Color), typeof(string), typeof(string)], null);
        ClientSendPing = Sender(assembly.GetType("Fika.Core.Main.PacketHandlers.ClientPacketSender"));
        ServerSendPing = Sender(assembly.GetType("Fika.Core.Main.PacketHandlers.ServerPacketSender"));

        var globals = assembly.GetType("Fika.Core.Main.Utils.FikaGlobals");
        _rangeField = globals?.GetField("PingRange", BindingFlags.Public | BindingFlags.Static);
        _maskField = globals?.GetField("PingMask", BindingFlags.Public | BindingFlags.Static);
        var camera = assembly.GetType("Fika.Core.Main.FreeCamera.FreeCameraController");
        _cameraActive = camera?.GetProperty("IsScriptActive", BindingFlags.Public | BindingFlags.Instance);

        return ReceivePing?.ReturnType == typeof(void) && ReceivePing.GetParameters()[0].Name == "location"
            && ClientSendPing != null && ServerSendPing != null
            && _rangeField?.FieldType == typeof(int) && _maskField?.FieldType == typeof(int)
            && typeof(Component).IsAssignableFrom(camera) && _cameraActive?.GetMethod?.ReturnType == typeof(bool);
    }

    private static MethodInfo Sender(Type type)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        if (type == null || !typeof(Player).IsAssignableFrom(type.GetField("_player", flags)?.FieldType)
            || type.GetField("_lastPingTime", flags)?.FieldType != typeof(DateTime))
            return null;

        var method = type.GetMethod("SendPing", flags, null, Type.EmptyTypes, null);
        return method?.ReturnType == typeof(void) ? method : null;
    }

    // Fika initializes the mask through Unity. Read both values once, on the first raycast.
    internal static int PingRange => _pingRange ??= (int)_rangeField.GetValue(null);
    internal static int PingMask => _pingMask ??= (int)_maskField.GetValue(null);

    internal static bool FreeCameraActive(GameWorld world)
    {
        var camera = world.GetComponent(Il2CppType.From(_cameraActive.DeclaringType));
        return camera != null && (bool)_cameraActive.GetValue(camera);
    }

    protected FikaCompat() { }

    internal static FikaCompat Create()
    {
        if (!_installed)
            return null;

        // Fika runs the tutorial as a solo EFT raid. Check once per player binding.
        try
        {
            if (_isTutorial?.Invoke() == true)
                return null;
        }
        catch (Exception ex)
        {
            Plugin.LogSource?.LogDebug($"Could not check Fika tutorial status ({ex.GetType().Name}).");
        }
        return new FikaCompat();
    }

    private PingHistory _pings;
    internal PingHistory Pings => _pings ??= new PingHistory();

    // CoopHandler maintains one live list through joins and extractions.
    private IReadOnlyList<Player> _players;

    private IReadOnlyList<Player> GetPlayers()
    {
        if (_players != null || _tryGetCoopHandler == null)
            return _players;

        try
        {
            object[] args = [null];
            if ((bool)_tryGetCoopHandler.Invoke(null, args) && args[0] is UnityEngine.Object handler && handler != null)
                _players = (IReadOnlyList<Player>)_humanPlayers.GetValue(handler);
        }
        catch (Exception ex)
        {
            Plugin.LogSource?.LogDebug($"Could not read Fika players ({ex.GetType().Name}).");
        }
        return _players;
    }

    internal bool HasLivingTeammate()
    {
        var players = GetPlayers();
        if (players == null)
            return false;

        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player != null && !player.IsYourPlayer && player.HealthController?.IsAlive == true)
                return true;
        }
        return false;
    }

    protected virtual int HumanCount => GetPlayers()?.Count ?? 0;

    protected virtual (int RaidId, bool IsLocal) HumanAt(int index)
    {
        Player player = _players[index];
        return player == null ? default : (player.RaidId, player.IsYourPlayer);
    }

    internal bool IsNonHumanPlayer(int raidId)
    {
        if (raidId == 0)
            return false;

        // Fika registers the local player even when hosting alone.
        bool hasLocalPlayer = false;
        int count = HumanCount;
        for (int i = 0; i < count; i++)
        {
            var human = HumanAt(i);
            if (human.RaidId == 0 || human.RaidId == raidId)
                return false;
            if (human.IsLocal)
                hasLocalPlayer = true;
        }
        return hasLocalPlayer;
    }
}
