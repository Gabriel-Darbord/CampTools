namespace CampTools;

// Pure rules, compiled into the offline checks too (tools/Checks).
public static class MenuRules
{
    public const float MinSpeed = 1, MaxSpeed = 8, DefaultSpeed = 3;

    // Unit flags (+0x14): bit 0 move, bit 1 draw, bit 3 fix; bit 4 is set while a
    // GUI unit is on screen (seen live 2026-12-19: 0xb hidden, 0x1b shown).
    public const uint ShownBit = 0x10;

    // GUI units that stay on screen outside menus (seen live in the field and the
    // hub on 2026-12-19), or that are loading and saving screens: they never count
    // as an open menu. Every HUD part (uGUIHud...) and announcement is left out too.
    private static readonly HashSet<string> NotMenus = new(StringComparer.Ordinal)
    {
        "uGUIChat", "uGUIChatSimplicity", "uGUICommonTimer", "uGUICollaboQuestProcess", "uGUICommonSaving",
        "uGUICommonSaveLoad", "uGUICommonLoading", "uGUICommonSubtitle", "uGUITypewriterSaving",
    };
    private static readonly string[] NotMenuPrefixes = ["uGUIHud", "uGUIAnnounce"];

    public static bool IsGui(string className) => className.StartsWith("uGUI", StringComparison.Ordinal);

    public static bool CountsAsMenu(string className) =>
        IsGui(className) && !NotMenus.Contains(className) && !NotMenuPrefixes.Any(p => className.StartsWith(p, StringComparison.Ordinal));

    // A line may be sped with the menus only while it holds no hunter, monster or
    // Palico (the main camera's line holds armour models, scoutflies and the like).
    public static bool SafeToSpeed(IEnumerable<string> classNames) =>
        !classNames.Any(c => c == "uPlayer" || c.StartsWith("uEm", StringComparison.Ordinal) || c.StartsWith("uOtomo", StringComparison.Ordinal));

    // NPC logic units (uNpcVillage, uAINpcVillage...), sped during NPC talks.
    public static bool IsNpcLogic(string className) =>
        className.StartsWith("uNpc", StringComparison.Ordinal) || className.StartsWith("uAINpc", StringComparison.Ordinal);

    // Whether two positions are within a distance (Poogie's collision position check).
    public static bool Near(System.Numerics.Vector3 a, System.Numerics.Vector3 b, float distance) =>
        float.IsFinite(a.X) && float.IsFinite(a.Y) && float.IsFinite(a.Z) && System.Numerics.Vector3.Distance(a, b) <= distance;

    public static bool Shown(uint flags) => (flags & ShownBit) != 0;

    public static float Speed(float value) => float.IsFinite(value) ? Math.Clamp(value, MinSpeed, MaxSpeed) : DefaultSpeed;

    // The speed the menu line gets this frame.
    public static float Wanted(Settings settings, int openMenus, bool inQuest) =>
        settings.Enabled && openMenus > 0 && (settings.InQuests || !inQuest) ? Speed(settings.Speed) : 1;

    // "uGUIQuestSelect" -> "QuestSelect", for the menu and the log.
    public static string ShortName(string className) => IsGui(className) ? className[4..] : className;

    public static string Describe(IEnumerable<string> classNames)
    {
        var names = classNames.Select(ShortName).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
        return names.Length == 0 ? "none" : string.Join(", ", names);
    }

    public static Settings Sanitize(Settings settings)
    {
        settings.Speed = Speed(settings.Speed);
        return settings;
    }
}

public sealed class Settings
{
    public bool Enabled { get; set; } = true;
    public float Speed { get; set; } = MenuRules.DefaultSpeed;
    public bool Camera { get; set; } = true;     // the camera line (quest counter and NPC pans) too
    public bool InQuests { get; set; } = true;   // also while a quest runs (camp equipment box, start menu)
    public bool NoPoogie { get; set; } = true;
    public bool Talks { get; set; } = true;      // NPC talks (their camera) count as a menu, outside quests; NoPoogie: hold Poogie still where it stands
}
