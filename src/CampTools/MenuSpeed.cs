using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Components;
using SharpPluginLoader.Core.Memory;
using System.Numerics;

namespace CampTools;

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
    // interaction. 0.3.0 held it far under the floor (+0x160 only): in game it
    // stayed visible, pinned in place and running on the spot. The user then
    // asked to keep it around, standing still (2026-12-20). So 0.3.1 waits until
    // Poogie stands still for a second, then holds it there: position (+0x160)
    // and collision position (+0xA50, SharpPluginLoader's Model layout, used only
    // if it is within 100 of the position) written back every frame, and its
    // animation layer (Model +0x468, class name checked) paused through the
    // loader's own speed lock. Untick to let it go.
    private const string PoogieClass = "uPugee";
    private const int Position = 0x160, CollisionPosition = 0xA50, AnimationLayer = 0x468;
    // 0.3.2: 0.3.1 waited for a whole second with under 0.5 of movement and
    // Poogie was never held in game ("Moves around"). Now its position is sampled
    // every 250 ms: it counts as standing when it moved less than 15 in the last
    // half second, and it is held anyway after 5 s of looking.
    private const long SampleMs = 250, WaitMs = 5000;
    private const float StandingMove = 15;
    private nint _poogie, _poogieVtable, _poogieLayer;
    private Vector3 _poogieHome, _poogieCollision;
    private bool _poogieHeld, _poogieCollisionOk;
    private readonly Queue<Vector3> _poogieSamples = new();
    private long _poogieSeenAt, _poogieNextSample;
    // 0.3.2 also: pausing the animation froze Poogie "in an odd pose" (user,
    // 2026-12-20, with 0.3.1). Now the animation Poogie plays while standing is
    // learned from the loader's animation hook (OnEntityAnimation), and while
    // held every other animation it starts (walking) is replaced by that one,
    // so it keeps its own idle loop. Paused only if no standing animation was
    // seen yet.
    private uint _poogieAnimation, _poogieIdle;
    private bool _poogieRedirect;
    private int _redirectLogs;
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
        if (guiUnits == 0) { Restore(); _guiLine = _cameraLine = _mainCameraLine = -1; DropPoogie("gone"); _npcLines.Clear(); return; }   // the game rebuilt its lines: search again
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
        UpdateNpcLines(talking ? wanted : 1);
        Applied = wanted;

        OpenMenus = MenuRules.Describe(_open);
        if (OpenMenus != _lastOpen)
        {
            _lastOpen = OpenMenus;
            Log.Info($"[CampTools] Menus open: {OpenMenus}; speed x{wanted:0.##}" + (inQuest ? " (in a quest)" : ""));
        }
    }

    // 0.3.1: in 0.3.0 the talk itself ran faster (camera and NPC models share the
    // main camera's line) but l'assistante's book menu then came after a pause:
    // the NPCs' own logic (uNpcVillage, uAINpcVillage, on other lines) still ran
    // at x1 and opened the menu on its own clock. While an NPC camera counts as a
    // menu, the lines holding that logic (and no hunter, monster or Palico) get
    // the same speed; looked for every 2 s while talking.
    private readonly List<int> _npcLines = new();
    private long _nextNpcSearch;
    private void UpdateNpcLines(float factor)
    {
        if (factor != 1 && Environment.TickCount64 >= _nextNpcSearch)
        {
            _nextNpcSearch = Environment.TickCount64 + 2000;
            var found = new List<int>();
            for (int line = 0; line < Lines; line++)
            {
                if (line == _guiLine || line == _cameraLine || line == _mainCameraLine) continue;
                var names = Units(line).Select(ClassOf).ToList();
                if (names.Any(MenuRules.IsNpcLogic) && MenuRules.SafeToSpeed(names)) found.Add(line);
            }
            if (!found.SequenceEqual(_npcLines))
            {
                foreach (var old in _npcLines.Except(found)) Set(old, 1);
                Log.Info("[CampTools] NPC logic on " + (found.Count == 0 ? "no line" : "lines " + string.Join(", ", found)) + ".");
                _npcLines.Clear(); _npcLines.AddRange(found);
            }
        }
        foreach (var line in _npcLines) Set(line, factor);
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

    private void UpdatePoogie(bool hold)
    {
        if (_poogie != 0 && MemoryUtil.Read<nint>(_poogie) != _poogieVtable) DropPoogie("gone");   // area change
        if (hold && Environment.TickCount64 >= _nextPoogieSearch)
        {
            _nextPoogieSearch = Environment.TickCount64 + 2000;
            nint found = 0;
            int foundLine = -1;
            for (int line = 0; line < Lines && found == 0; line++)
            {
                found = Units(line).FirstOrDefault(u => ClassOf(u) == PoogieClass);
                if (found != 0) foundLine = line;
            }
            if (found != _poogie)
            {
                DropPoogie(found == 0 ? "not here" : "seen");
                _poogie = found;
                _poogieVtable = found == 0 ? 0 : MemoryUtil.Read<nint>(found);
                _poogieSamples.Clear();
                _poogieSeenAt = _poogieNextSample = Environment.TickCount64;
                if (found != 0) Log.Info($"[CampTools] Poogie found on line {foundLine}.");
            }
        }
        if (_poogie == 0) return;
        if (!hold) { if (_poogieHeld) { DropPoogie("free"); Log.Info("[CampTools] Poogie free again."); } return; }

        ref var position = ref MemoryUtil.GetRef<Vector3>(_poogie + Position);
        if (_poogieHeld)
        {
            position = _poogieHome;
            if (_poogieCollisionOk) MemoryUtil.GetRef<Vector3>(_poogie + CollisionPosition) = _poogieCollision;
            return;
        }
        var now = position;
        long time = Environment.TickCount64;
        if (time >= _poogieNextSample)
        {
            _poogieNextSample = time + SampleMs;
            _poogieSamples.Enqueue(now);
            while (_poogieSamples.Count > 3) _poogieSamples.Dequeue();
        }
        float moved = _poogieSamples.Count == 3 ? Vector3.Distance(_poogieSamples.Peek(), now) : float.MaxValue;
        bool standing = moved < StandingMove, waited = time - _poogieSeenAt >= WaitMs;
        if (standing && _poogieAnimation != 0) _poogieIdle = _poogieAnimation;   // what it plays while standing
        if (!standing && !waited) { Poogie = "waiting for it to stand still"; return; }

        _poogieHome = now;
        _poogieCollision = MemoryUtil.Read<Vector3>(_poogie + CollisionPosition);
        _poogieCollisionOk = MenuRules.Near(_poogieCollision, now, 100);
        nint layer = MemoryUtil.Read<nint>(_poogie + AnimationLayer);
        bool layerOk = layer != 0 && ClassOf(layer).Contains("AnimationLayer", StringComparison.Ordinal);
        _poogieRedirect = _poogieIdle != 0;
        if (!_poogieRedirect && layerOk) { _poogieLayer = layer; new AnimationLayerComponent(layer).Pause(); }
        if (_poogieRedirect && layerOk && _poogieAnimation != _poogieIdle) new AnimationLayerComponent(layer).DoAnimation(_poogieIdle);
        _poogieHeld = true;
        Poogie = _poogieRedirect ? "held still, idling" : layerOk ? "held still (paused)" : "held in place (animation not found)";
        Log.Info($"[CampTools] Poogie held still at {now} ({(standing ? $"standing, moved {moved:0.#} in 0.5 s" : "after 5 s, still moving")})" + (_poogieCollisionOk ? "" : " (collision position not used)")
            + (_poogieRedirect ? $", idle animation {new AnimationId(_poogieIdle)} kept (others replaced)." : layerOk ? ", no standing animation seen: animation paused." : $", animation layer not found ({(layer == 0 ? "none" : ClassOf(layer))})."));
    }

    // Lets Poogie go: unpauses its animation (only removes the loader's speed
    // lock, safe even if the object is already freed) and stops holding it.
    private void DropPoogie(string status)
    {
        if (_poogieLayer != 0) new AnimationLayerComponent(_poogieLayer).Resume();
        _poogieLayer = 0;
        _poogieHeld = false;
        _poogieRedirect = false;
        if (status != "free") { _poogie = 0; _poogieVtable = 0; _poogieAnimation = _poogieIdle = 0; }
        Poogie = status;
    }

    // From the loader's animation hook (game thread): remembers what Poogie
    // plays, and while it is held replaces anything but its idle animation.
    public void OnAnimation(nint entity, ref AnimationId animation)
    {
        if (entity == 0 || entity != _poogie) return;
        if (_poogieHeld && _poogieRedirect && animation.FullId != _poogieIdle)
        {
            if (_redirectLogs++ < 10) Log.Info($"[CampTools] Poogie: animation {animation} replaced by idle {new AnimationId(_poogieIdle)}.");
            animation = new AnimationId(_poogieIdle);
        }
        _poogieAnimation = animation.FullId;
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
            if (_leftAlone.Add(line)) Log.Info($"[CampTools] Line {line} runs at x{current:0.##}, not changing it.");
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
            Log.Error($"[CampTools] {Error}");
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
        Log.Info($"[CampTools] Menus on line {_guiLine} ({bestGui} menus), camera pans " + (_cameraLine >= 0 ? $"on line {_cameraLine}" : "not found") + (_mainCameraLine >= 0 ? $", main camera on line {_mainCameraLine}." : ", main camera not found."));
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
            Log.Info($"[CampTools] Main camera on line {line}.");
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
