using CampTools;

int failures = 0;
void Require(bool condition, string message) { if (!condition) { failures++; Console.WriteLine("FAIL: " + message); } }

// Which GUI units count as an open menu.
foreach (var menu in new[] { "uGUIQuestSelect", "uGUICounterMap", "uGUIStartMenu", "uGUIEquipFilter", "uGUITopMenuList", "uGUIQuestPrepare", "uGUICommonCursor" })
    Require(MenuRules.CountsAsMenu(menu), $"{menu} should count as a menu");
foreach (var other in new[] { "uGUIHudRadar", "uGUIHudResultMenu", "uGUIChat", "uGUICommonTimer", "uGUICollaboQuestProcess", "uGUICommonSaveLoad", "uGUICommonLoading", "uGUIAnnounceQuest", "uMhEffect", "" })
    Require(!MenuRules.CountsAsMenu(other), $"{other} should not count as a menu");
Require(MenuRules.Shown(0x1b) && !MenuRules.Shown(0xb) && !MenuRules.Shown(0x9), "Shown bit");

// The main camera's line is sped only without hunters, monsters or Palicoes on it.
Require(MenuRules.SafeToSpeed(["uMhCamera", "uPlCombineArmor", "uGuideInsect", "uCatFace", "uMhModel"]), "Camera line seen in the field is safe");
Require(!MenuRules.SafeToSpeed(["uMhCamera", "uPlayer"]) && !MenuRules.SafeToSpeed(["uMhCamera", "uEm001_00"]) && !MenuRules.SafeToSpeed(["uOtomo"]), "Hunter, monster, Palico not sped");
Require(MenuRules.SafeToSpeed([]), "Empty line safe");
Require(MenuRules.IsNpcLogic("uNpcVillage") && MenuRules.IsNpcLogic("uAINpcVillage") && !MenuRules.IsNpcLogic("uPugee") && !MenuRules.IsNpcLogic("uOtomo") && !MenuRules.IsNpcLogic("uGUINpc"), "NPC logic classes");
Require(MenuRules.Near(new(1, 2, 3), new(1, 2, 50), 100) && !MenuRules.Near(new(1, 2, 3), new(1, 2, 500), 100) && !MenuRules.Near(new(float.NaN, 0, 0), new(0, 0, 0), 100), "Near positions");

// Speed limits and when it applies.
Require(MenuRules.Speed(20) == MenuRules.MaxSpeed && MenuRules.Speed(.2f) == 1 && MenuRules.Speed(float.NaN) == MenuRules.DefaultSpeed, "Speed clamp");
var on = new Settings { Speed = 4 };
Require(MenuRules.Wanted(on, 1, false) == 4, "Speed while a menu is open");
Require(MenuRules.Wanted(on, 0, false) == 1, "No menu, normal speed");
Require(MenuRules.Wanted(new Settings { Enabled = false, Speed = 4 }, 2, false) == 1, "Switched off");
Require(MenuRules.Wanted(new Settings { Speed = 4, InQuests = false }, 1, true) == 1, "Off during quests");
Require(MenuRules.Wanted(new Settings { Speed = 4, InQuests = false }, 1, false) == 4, "Hub still fast");
Require(MenuRules.Sanitize(new Settings { Speed = 99 }).Speed == MenuRules.MaxSpeed, "Sanitize speed");

// Names for the menu and the log.
Require(MenuRules.Describe(["uGUIQuestSelect", "uGUICounterMap", "uGUIQuestSelect"]) == "CounterMap, QuestSelect", "Describe");
Require(MenuRules.Describe([]) == "none", "Describe none");

Console.WriteLine(failures == 0 ? "Checks PASS" : $"Checks FAILED: {failures}");
return failures == 0 ? 0 : 1;
