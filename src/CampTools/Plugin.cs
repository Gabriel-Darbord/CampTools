using System.Numerics;
using System.Text.Json;
using ImGuiNET;
using SharpPluginLoader.Core;

namespace CampTools;

// Comfort for the game's own menus. 0.1.0: faster menu animations and
// quest-counter camera pans (MenuSpeed.cs). Settings live in SharpPluginLoader's
// F9 menu and in %APPDATA%\CampTools\settings.json, outside the game folder.
// Local only: nothing is sent to other players.
public sealed class Plugin : IPlugin
{
    public string Name => "CampTools";
    public string Author => "CampTools";
    private static readonly string Version = typeof(Plugin).Assembly.GetName().Version!.ToString(3);

    private static readonly Vector4 Accent = new(.95f, .62f, .25f, 1), Dim = new(.62f, .64f, .70f, 1), OnColor = new(.45f, .88f, .50f, 1);
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CampTools", "settings.json");
    // Before 0.3.0 the mod was called MenuTools: its settings are read once if CampTools has none yet.
    private static readonly string OldSettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MenuTools", "settings.json");

    private readonly object _gate = new();
    private readonly object _settingsGate = new();
    private readonly MenuSpeed _speed = new();
    private Settings _settings = new();
    private volatile bool _inQuest;
    private volatile string _status = "starting";
    private bool _failed;

    public void OnLoad()
    {
        try
        {
            var path = File.Exists(SettingsPath) ? SettingsPath : OldSettingsPath;
            if (File.Exists(path) && JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) is { } loaded)
            {
                _settings = MenuRules.Sanitize(loaded);
                if (path == OldSettingsPath) { Log.Info("[CampTools] Settings taken over from MenuTools."); SaveSettings(_settings); }
            }
        }
        catch (Exception error) { Log.Error($"[CampTools] Settings not read, using defaults: {error.Message}"); }
        Log.Info($"[CampTools] {Version} loaded: menus x{_settings.Speed:0.##} ({(_settings.Enabled ? "on" : "off")}).");
    }

    public void OnUnload()
    {
        lock (_gate)
        {
            try { _speed.Restore(); } catch (Exception error) { Log.Error($"[CampTools] Speed not restored: {error.Message}"); }
        }
    }

    public void OnQuestEnter(int questId) => _inQuest = true;
    public void OnQuestLeave(int questId) => _inQuest = false;

    // Keeps Poogie on its idle animation while it is held (Keep Poogie still).
    public void OnEntityAnimation(SharpPluginLoader.Core.Entities.Entity entity, ref SharpPluginLoader.Core.Components.AnimationId animationId, ref float startFrame, ref float interFrame)
    {
        try { _speed.OnAnimation(entity.Instance, ref animationId); }
        catch (Exception error) { Log.Error($"[CampTools] Poogie animation: {error.Message}"); }
    }

    public void OnUpdate(float deltaTime)
    {
        if (_failed) return;
        lock (_gate)
        {
            try
            {
                _speed.Update(_settings, _inQuest);
                _status = _speed.Error.Length > 0 ? _speed.Error
                    : _speed.Applied != 1 ? $"x{_speed.Applied:0.##} now: {_speed.OpenMenus}"
                    : $"no menu open{(_settings.Enabled && !_settings.InQuests && _inQuest ? " (off during quests)" : "")}";
            }
            catch (Exception error)
            {
                _failed = true;
                _status = "stopped after an error, see the log";
                Log.Error($"[CampTools] {error}");
                try { _speed.Restore(); } catch { }
            }
        }
    }

    // Section in SharpPluginLoader's F9 menu (render thread: only settings change here).
    public void OnImGuiRender()
    {
        var settings = _settings;
        if (!ImGui.CollapsingHeader($"Camp (CampTools {Version})##CampTools", ImGuiTreeNodeFlags.DefaultOpen)) return;

        bool changed = false;
        bool enabled = settings.Enabled;
        if (ImGui.Checkbox("Faster menus##CampTools", ref enabled)) { settings.Enabled = enabled; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Menu animations (quest counter, start menu, equipment box, ...) run faster while a menu is on screen.");

        float speed = settings.Speed;
        ImGui.SetNextItemWidth(220);
        if (Slider.Float("Speed##CampTools", ref speed, MenuRules.MinSpeed, MenuRules.MaxSpeed, "x%.1f", MenuRules.DefaultSpeed))
            settings.Speed = MenuRules.Speed(speed);
        changed |= Slider.Done;

        bool camera = settings.Camera;
        if (ImGui.Checkbox("Camera pans too##CampTools", ref camera)) { settings.Camera = camera; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(_speed.CameraFound ? "The camera moves at the quest counter and around NPCs also speed up." : "Camera pans not found yet: only menus speed up.");

        bool inQuests = settings.InQuests;
        if (ImGui.Checkbox("During quests too##CampTools", ref inQuests)) { settings.InQuests = inQuests; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Camp equipment box, start menu, item box in a quest.\nWhile a menu is open, some visual effects and HUD animations also run faster.");

        bool talks = settings.Talks;
        if (ImGui.Checkbox("NPC talks too##CampTools", ref talks)) { settings.Talks = talks; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Talking to l'assistante, a receptionist or another NPC in the hub plays faster.");

        bool noPoogie = settings.NoPoogie;
        if (ImGui.Checkbox("Keep Poogie still##CampTools", ref noPoogie)) { settings.NoPoogie = noPoogie; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"Once Poogie stands still, it stays there, not moving, so it cannot wander onto the quest board.\nUntick to let it go. Poogie: {_speed.Poogie}.");

        ImGui.TextColored(Dim, "Status:");
        ImGui.SameLine();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 420);
        ImGui.TextColored(_speed.Applied != 1 ? OnColor : _speed.Error.Length > 0 || _failed ? Accent : Dim, _status);
        ImGui.PopTextWrapPos();
        ImGui.TextColored(Dim, Slider.Hint);

        if (changed) SaveSettings(settings);
    }

    private void SaveSettings(Settings settings)
    {
        lock (_settingsGate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
                var temporary = SettingsPath + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temporary, SettingsPath, true);
            }
            catch (Exception error) { Log.Error($"[CampTools] Settings not saved: {error.Message}"); }
        }
    }
}
