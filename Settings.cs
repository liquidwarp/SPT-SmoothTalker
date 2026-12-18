using BepInEx.Configuration;
using EFT;

namespace SmoothTalker;

internal static class Settings
{
    private const string GeneralSection = "1. General";
    private const string KillsSection = "2. Kills";
    private const string ReloadSection = "3. Reload";
    private const string OutOfAmmoSection = "4. Out of Ammo";
    private const string GrenadeSection = "5. Grenade";
    private const string ShotAtSection = "6. Shot At";
    private const string EnemySpottedSection = "7. Enemy Spotted";
    private const string ConfirmationSection = "8. Confirmation";

    public static ConfigEntry<bool> Enabled { get; private set; }
    public static ConfigEntry<float> Cooldown { get; private set; }
    public static ConfigEntry<bool> CombatOnly { get; private set; }
    public static ConfigEntry<float> CombatTimeout { get; private set; }
    public static ConfigEntry<bool> MultiplayerOnly { get; private set; }
    public static ConfigEntry<float> KillDelay { get; private set; }
    public static ConfigEntry<EPhraseTrigger> PmcVoiceTrigger { get; private set; }
    public static ConfigEntry<EPhraseTrigger> ScavVoiceTrigger { get; private set; }
    public static ConfigEntry<EPhraseTrigger> OtherKillVoiceTrigger { get; private set; }
    public static ConfigEntry<bool> ReloadEnabled { get; private set; }
    public static ConfigEntry<EPhraseTrigger> ReloadTrigger { get; private set; }
    public static ConfigEntry<bool> OutOfAmmoEnabled { get; private set; }
    public static ConfigEntry<EPhraseTrigger> OutOfAmmoTrigger { get; private set; }
    public static ConfigEntry<bool> GrenadeEnabled { get; private set; }
    public static ConfigEntry<EPhraseTrigger> GrenadeTrigger { get; private set; }
    public static ConfigEntry<bool> ShotAtEnabled { get; private set; }
    public static ConfigEntry<float> ShotAtMaxDistance { get; private set; }
    public static ConfigEntry<float> ShotAtCooldown { get; private set; }
    public static ConfigEntry<EPhraseTrigger> ShotAtTrigger { get; private set; }
    public static ConfigEntry<bool> EnemySpottedEnabled { get; private set; }
    public static ConfigEntry<bool> EnemySpottedOutOfCombatOnly { get; private set; }
    public static ConfigEntry<EPhraseTrigger> EnemySpottedTrigger { get; private set; }
    public static ConfigEntry<bool> PingSuppressionEnabled { get; private set; }
    public static ConfigEntry<float> PingSuppressionRadius { get; private set; }
    public static ConfigEntry<float> PingSuppressionExpiry { get; private set; }
    public static ConfigEntry<EPhraseTrigger> PingSuppressionTrigger { get; private set; }

    public static void Init(ConfigFile config)
    {
        var order = 1000;

        ConfigEntry<T> Bind<T>(string section, string key, T value, string description, AcceptableValueBase range = null) =>
            config.Bind(section, key, value, new ConfigDescription(description, range,
                new ConfigurationManagerAttributes { Order = order--, IsAdvanced = false }));

        Enabled = Bind(GeneralSection, "Enabled", true,
            "Master toggle for all voicelines.");
        Cooldown = Bind(GeneralSection, "Cooldown (seconds)", 5f,
            "Minimum seconds between any voiceline to avoid spam.",
            new AcceptableValueRange<float>(0f, 30f));
        CombatOnly = Bind(GeneralSection, "Combat Only", true,
            "Only play voicelines (kills, reload, out-of-ammo) when in combat.\n" +
            "Combat = player fired a shot within the timeout window.\n" +
            "Grenade throws and shot-at voicelines always play regardless of this setting.");
        CombatTimeout = Bind(GeneralSection, "Combat Timeout (seconds)", 2f,
            "How many seconds after the last shot until the player is considered out of combat.",
            new AcceptableValueRange<float>(1f, 60f));
        MultiplayerOnly = Bind(GeneralSection, "Not a schizophrenic", false,
            "Only play voicelines when at least one other human player is alive.\n" +
            "Requires Fika. Without Fika, this setting silences regular voice lines.");

        KillDelay = Bind(KillsSection, "Kill Delay (seconds)", 0f,
            "Delay before playing a kill voiceline.",
            new AcceptableValueRange<float>(0f, 30f));
        PmcVoiceTrigger = Bind(KillsSection, "PMC Kill Voice", EPhraseTrigger.EnemyDown,
            "Voice line when killing a PMC (USEC/BEAR).");
        ScavVoiceTrigger = Bind(KillsSection, "Scav Kill Voice", EPhraseTrigger.ScavDown,
            "Voice line when killing a Scav.");
        OtherKillVoiceTrigger = Bind(KillsSection, "Other Kill Voice", EPhraseTrigger.GoodWork,
            "Voice line when killing anything else (Bosses, Guards, Custom bots, etc).");

        ReloadEnabled = Bind(ReloadSection, "Enabled", true,
            "Play a voice line when reloading.");
        ReloadTrigger = Bind(ReloadSection, "Voice Trigger", EPhraseTrigger.OnWeaponReload,
            "Voice line to play on reload.");

        OutOfAmmoEnabled = Bind(OutOfAmmoSection, "Enabled", false,
            "Play a voice line on dry fire (empty chamber).");
        OutOfAmmoTrigger = Bind(OutOfAmmoSection, "Voice Trigger", EPhraseTrigger.OnOutOfAmmo,
            "Voice line to play when out of ammo.");

        GrenadeEnabled = Bind(GrenadeSection, "Enabled", true,
            "Play a voice line when throwing a grenade.");
        GrenadeTrigger = Bind(GrenadeSection, "Voice Trigger", EPhraseTrigger.OnGrenade,
            "Voice line to play on grenade throw.");

        ShotAtEnabled = Bind(ShotAtSection, "Enabled", true,
            "Play a voice line when a bullet passes close enough to trigger the vanilla flying-bullet vignette effect.");
        ShotAtMaxDistance = Bind(ShotAtSection, "Max distance to the shot", 5f,
            "Voiceline only plays if the shot passes closer than this distance.",
            new AcceptableValueRange<float>(0f, 50f));
        ShotAtCooldown = Bind(ShotAtSection, "Cooldown (seconds)", 20f,
            "Seconds before another shot-at voice line can play. New shot-at triggers during cooldown restart this timer.",
            new AcceptableValueRange<float>(0f, 120f));
        ShotAtTrigger = Bind(ShotAtSection, "Voice Trigger", EPhraseTrigger.Spreadout,
            "Voice line to play when being shot at.");

        EnemySpottedEnabled = Bind(EnemySpottedSection, "Enabled", true,
            "Play a voice line when your Fika ping targets an enemy player.");
        EnemySpottedOutOfCombatOnly = Bind(EnemySpottedSection, "Only Play While Out Of Combat", true,
            "Only play the enemy spotted voice line when you are not already in combat.");
        EnemySpottedTrigger = Bind(EnemySpottedSection, "Voice Trigger", EPhraseTrigger.OnRepeatedContact,
            "Voice line to play when pinging an enemy player.");

        PingSuppressionEnabled = Bind(ConfirmationSection, "Enabled", true,
            "When enabled, pinging near an existing teammate ping plays a confirmation voice line\n" +
            "and suppresses both the outbound PingPacket and local visual ping.\n" +
            "Requires Fika to be installed.");
        PingSuppressionRadius = Bind(ConfirmationSection, "Suppression Radius (meters)", 5f,
            "How close (in metres) your ping target must be to an existing teammate ping\n" +
            "for suppression to kick in.",
            new AcceptableValueRange<float>(0.5f, 30f));
        PingSuppressionExpiry = Bind(ConfirmationSection, "Suppression Delay (seconds)", 5f,
            "How long after a friendly ping you will confirm instead of placing your own ping.",
            new AcceptableValueRange<float>(0.5f, 30f));
        PingSuppressionTrigger = Bind(ConfirmationSection, "Confirmation Voice", EPhraseTrigger.Roger,
            "Voice line played on the local player when a ping is suppressed because a\n" +
            "teammate already marked that location.");
    }
}
