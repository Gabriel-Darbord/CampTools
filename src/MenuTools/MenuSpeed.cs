using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Memory;
using System.Numerics;

namespace MenuTools;

// Faster menus. The game updates its objects ("units") on 32 move lines held
// by the sMhUnit singleton; each line has a speed factor (mDeltaTime, normally
// 1) that scales the frame time of every unit on it. All menus (uGUI...) are
// units on one line, shared with HUD parts and some visual effects; the
// interpolating camera behind the quest counter and NPC pans is alone on
// another; the main camera (uMhCamera), which plays the zoom after "New quest"
// or "Join" at the counter (seen with the watcher on 2026-12-20), shares a
// third line with armour models and scoutflies, and is sped only while that
// line holds no hunter, monster or Palico. While a menu is on screen this raises both factors and puts them
// back to 1 when the last menu closes (layout from the game's own type data:
// sUnit.mMoveLine at +0x38, 0xF8 apart; MoveLine.mDeltaTime +0x64; checked
// live on 2026-12-19). Lines are found by what they hold, not by number, and
// the line type is checked by name before anything is written.
internal sealed class MenuSpeed
{
    private const int Lines = 32, LinesOffset = 0x38, LineSize = 0xF8, LineFactor = 0x64, LineTop = 0x48;
    private const int UnitNext = 0x30, UnitFlags = 0x14, MaxUnits = 5000;
    private const string CameraClass = "uInterpolationCamera", MainCameraClass = "uMhCamera";
    // 0.2.1: talking to an NPC (l'assistante, recorded 2026-12-20) plays about 5 s
    // with no menu on screen, only a uMhSimpleCamera added to the main camera's
    // line (it also appears for the quest-counter zoom and is gone otherwise).
    // Outside quests, that camera counts as an open menu, for 15 s at most per
    // camera: one was once seen staying on that line until the next area load.
    private const string TalkCameraClass = "uMhSimpleCamera";
    private const long TalkCameraMs = 15000;
    private nint _talkCamera;
    private long _talkCameraSince;

    private nint _system;
    private int _guiLine = -1, _cameraLine = -1, _mainCameraLine = -1;
    private readonly Dictionary<nint, string> _classes = new();      // vtable -> class name
    private readonly Dictionary<int, float> _written = new();        // line -> factor we wrote
    private readonly HashSet<int> _leftAlone = new();                // lines found at another speed (logged once)
    private readonly List<string> _open = new();
    private string _lastOpen = "";
    private long _nextSearch, _nextCameraSearch;

    public string Error { get; private set; } = "";
    public string OpenMenus { get; private set; } = "none";
    public float Applied { get; private set; } = 1;
    public bool CameraFound => _cameraLine >= 0;
    public string Poogie { get; private set; } = "not seen yet";

    // Poogie (uPugee, on an NPC line) wanders onto the quest board and takes the
    // interaction. While the setting is on it is held far under the floor every
    // frame and put back where it was when the setting goes off. Its position is
    // the usual unit position (+0x160, x y z floats; read live 2026-12-20: it
    // stays put while Poogie idles).
    private const string PoogieClass = "uPugee";
    private const int Position = 0x160;
    private const float Banish = 20000;
    private nint _poogie, _poogieVtable;
    private Vector3 _poogieHome;
    private bool _poogieAway;
    private long _nextPoogieSearch;

    public void Update(Settings settings, bool inQuest)
    {
        if (Error.Length > 0) return;
        if (_guiLine < 0 && !Find()) { OpenMenus = "menus not found yet"; return; }
        if (_mainCameraLine < 0) FindMainCamera();   // it does not exist yet at the title screen

        _open.Clear();
        int guiUnits = 0;
        foreach (var unit in Units(_guiLine))
        {
            var name = ClassOf(unit);
            if (!MenuRules.IsGui(name)) continue;
            guiUnits++;
            if (MenuRules.CountsAsMenu(name) && MenuRules.Shown(MemoryUtil.Read<uint>(unit + UnitFlags))) _open.Add(name);
        }
        if (guiUnits == 0) { Restore(); _guiLine = _cameraLine = _mainCameraLine = -1; _poogie = 0; return; }   // the game rebuilt its lines: search again
        UpdatePoogie(settings.NoPoogie);

        bool talking = settings.Talks && !inQuest && _mainCameraLine >= 0 && TalkCameraFresh();
        if (talking) _open.Add("NPC camera");
        float wanted = MenuRules.Wanted(settings, _open.Count, inQuest);
        Set(_guiLine, wanted);
        if (_cameraLine >= 0) Set(_cameraLine, settings.Camera ? wanted : 1);
        if (_mainCameraLine >= 0)
        {
            bool safe = MenuRules.SafeToSpeed(Units(_mainCameraLine).Select(ClassOf));
            Set(_mainCameraLine, settings.Camera && safe ? wanted : 1);
        }
        Applied = wanted;

        OpenMenus = MenuRules.Describe(_open);
        if (OpenMenus != _lastOpen)
        {
            _lastOpen = OpenMenus;
            Log.Info($"[MenuTools] Menus open: {OpenMenus}; speed x{wanted:0.##}" + (inQuest ? " (in a quest)" : ""));
        }
    }

    private bool TalkCameraFresh()
    {
        nint camera = Units(_mainCameraLine).FirstOrDefault(u => ClassOf(u) == TalkCameraClass);
        if (camera != _talkCamera) { _talkCamera = camera; _talkCameraSince = Environment.TickCount64; }
        return camera != 0 && Environment.TickCount64 - _talkCameraSince < TalkCameraMs;
    }

    // Puts back every factor this mod changed, if it still holds our value.
    public void Restore()
    {
        foreach (var line in _written.Keys.ToArray()) Set(line, 1);
        Applied = 1;
        UpdatePoogie(false);
    }

    private void UpdatePoogie(bool banish)
    {
        if (_poogie != 0 && MemoryUtil.Read<nint>(_poogie) != _poogieVtable) { _poogie = 0; _poogieAway = false; }   // gone (area change)
        if (banish && Environment.TickCount64 >= _nextPoogieSearch)
        {
            _nextPoogieSearch = Environment.TickCount64 + 2000;
            nint found = 0;
            for (int line = 0; line < Lines && found == 0; line++)
                found = Units(line).FirstOrDefault(u => ClassOf(u) == PoogieClass);
            if (found != _poogie) { _poogie = found; _poogieAway = false; _poogieVtable = found == 0 ? 0 : MemoryUtil.Read<nint>(found); }
            if (found == 0) Poogie = "not here";
        }
        if (_poogie == 0) return;

        ref var position = ref MemoryUtil.GetRef<Vector3>(_poogie + Position);
        if (banish)
        {
            if (!_poogieAway)
            {
                _poogieHome = position;
                _poogieVtable = MemoryUtil.Read<nint>(_poogie);
                _poogieAway = true;
                Log.Info("[MenuTools] Poogie sent away.");
            }
            position = _poogieHome with { Y = _poogieHome.Y - Banish };
            Poogie = "sent away";
        }
        else if (_poogieAway)
        {
            position = _poogieHome;
            _poogieAway = false;
            Poogie = "back";
            Log.Info("[MenuTools] Poogie back.");
        }
    }

    private void Set(int line, float factor)
    {
        nint address = Line(line) + LineFactor;
        float current = MemoryUtil.Read<float>(address);
        if (factor == 1)
        {
            if (_written.Remove(line, out var ours) && current == ours) MemoryUtil.GetRef<float>(address) = 1f;
            return;
        }
        if (!_written.ContainsKey(line) && current != 1)
        {
            // Someone else (the game or another mod) slowed or sped this line: leave it.
            if (_leftAlone.Add(line)) Log.Info($"[MenuTools] Line {line} runs at x{current:0.##}, not changing it.");
            return;
        }
        if (current != factor) MemoryUtil.GetRef<float>(address) = factor;
        _written[line] = factor;
    }

    private bool Find()
    {
        if (Environment.TickCount64 < _nextSearch) return false;
        _nextSearch = Environment.TickCount64 + 2000;

        var system = SingletonManager.GetSingleton("sMhUnit");
        if (system is null || system.Instance == 0) return false;
        _system = system.Instance;
        var lineType = new MtObject(Line(0)).GetDti()?.Name;
        if (lineType != "sUnit::MoveLine")
        {
            Error = $"unexpected game layout (line type {lineType ?? "none"}), menu speed off";
            Log.Error($"[MenuTools] {Error}");
            return false;
        }

        int bestGui = 0;
        _guiLine = _cameraLine = _mainCameraLine = -1;
        for (int line = 0; line < Lines; line++)
        {
            int gui = 0, total = 0, cameras = 0, main = 0;
            foreach (var unit in Units(line))
            {
                var name = ClassOf(unit);
                total++;
                if (MenuRules.IsGui(name)) gui++;
                if (name == CameraClass) cameras++;
                if (name == MainCameraClass) main++;
            }
            if (gui > bestGui) { bestGui = gui; _guiLine = line; }
            if (cameras > 0 && cameras == total) _cameraLine = line;   // only a line that holds nothing else
            if (main > 0) _mainCameraLine = line;
        }
        if (_mainCameraLine == _guiLine || _mainCameraLine == _cameraLine) _mainCameraLine = -1;
        if (_guiLine < 0) return false;
        Log.Info($"[MenuTools] Menus on line {_guiLine} ({bestGui} menus), camera pans " + (_cameraLine >= 0 ? $"on line {_cameraLine}" : "not found") + (_mainCameraLine >= 0 ? $", main camera on line {_mainCameraLine}." : ", main camera not found."));
        return true;
    }

    // The main camera's line, looked for every 2 s until found (0.2.0 looked only
    // once, at the title screen, before the camera exists).
    private void FindMainCamera()
    {
        if (Environment.TickCount64 < _nextCameraSearch) return;
        _nextCameraSearch = Environment.TickCount64 + 2000;
        for (int line = 0; line < Lines; line++)
        {
            if (line == _guiLine || line == _cameraLine) continue;
            if (!Units(line).Any(u => ClassOf(u) == MainCameraClass)) continue;
            _mainCameraLine = line;
            Log.Info($"[MenuTools] Main camera on line {line}.");
            return;
        }
    }

    private nint Line(int index) => _system + LinesOffset + index * LineSize;

    private IEnumerable<nint> Units(int line)
    {
        nint unit = MemoryUtil.Read<nint>(Line(line) + LineTop);
        for (int count = 0; unit != 0 && count < MaxUnits; count++)
        {
            yield return unit;
            unit = MemoryUtil.Read<nint>(unit + UnitNext);
        }
    }

    private string ClassOf(nint unit)
    {
        nint vtable = MemoryUtil.Read<nint>(unit);
        if (_classes.TryGetValue(vtable, out var name)) return name;
        name = new MtObject(unit).GetDti()?.Name ?? "";
        _classes[vtable] = name;
        return name;
    }
}
