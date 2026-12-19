using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using EFT;
using HarmonyLib;
using UnityEngine;

namespace SmoothTalker.Compat;

internal sealed class FikaCompat
{
    internal const string Guid = "com.fika.core";

    private static bool _installed;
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

    internal static bool Init()
    {
        _installed = Chainloader.PluginInfos.ContainsKey(Guid);
        if (!_installed)
            return false;

        var handler = AccessTools.TypeByName("Fika.Core.Main.Components.CoopHandler");
        var lookup = handler?.GetMethod("TryGetCoopHandler", BindingFlags.Public | BindingFlags.Static,
            null, [handler.MakeByRefType()], null);
        var humans = handler?.GetProperty("HumanPlayers", BindingFlags.Public | BindingFlags.Instance);
        if (lookup?.ReturnType != typeof(bool) || !lookup.GetParameters()[0].IsOut
            || humans?.GetMethod == null || !typeof(IReadOnlyList<Player>).IsAssignableFrom(humans.PropertyType))
        {
            Plugin.LogSource.LogWarning("Fika player list unavailable. Fika integration is disabled.");
            return false;
        }

        _tryGetCoopHandler = lookup;
        _humanPlayers = humans;

        var assembly = handler.Assembly;
        var factory = assembly.GetType("Fika.Core.Main.Factories.PingFactory");
        var marker = factory?.GetNestedType("PlayerPing");
        PlayerPing = marker?.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
            null, [typeof(Vector3).MakeByRefType(), typeof(object), typeof(Color)], null);
        if (PlayerPing?.ReturnType != typeof(void) || PlayerPing.GetParameters()[1].Name != "userObject")
        {
            PlayerPing = null;
            Plugin.LogSource.LogWarning("Fika PlayerPing.Initialize changed. Enemy spotting is disabled.");
        }

        if (!ResolveConfirmation(assembly, factory))
        {
            ReceivePing = null;
            Plugin.LogSource.LogWarning("Fika ping API changed. Ping confirmation is disabled.");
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
        var camera = world.GetComponent(_cameraActive.DeclaringType);
        return camera != null && (bool)_cameraActive.GetValue(camera);
    }

    internal FikaCompat(IReadOnlyList<Player> players = null) => _players = players;

    // A missing API on an installed Fika client must not look like a solo raid.
    internal static FikaCompat Create() => _installed ? new FikaCompat() : null;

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
            Plugin.LogSource.LogDebug($"Could not read Fika players ({ex.GetType().Name}).");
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

    internal bool IsNonHumanPlayer(string profileId)
    {
        if (string.IsNullOrEmpty(profileId))
            return false;

        var players = GetPlayers();
        if (players == null)
            return false;

        // Fika registers the local player in every raid, even when hosting alone.
        bool hasLocalPlayer = false;
        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player == null || string.IsNullOrEmpty(player.Profile?.Id) || player.ProfileId == profileId)
                return false;
            if (player.IsYourPlayer)
                hasLocalPlayer = true;
        }
        return hasLocalPlayer;
    }
}
