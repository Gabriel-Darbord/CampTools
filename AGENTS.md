# MenuTools

Read README.md first. Comfort for the game's own menus (faster animations;
later: bulk-deleting investigations, sorted skill lists). Started 2026-12-19
(Claude) at the user's request.

- Independent repository: no code, launcher or configuration may depend on a
  sibling mod or on the personal profile tool (ModProfiles). Build outputs
  and the manifest are consumed externally.
- Profiles: develop, build and stage here only. Installing, switching
  profiles and editing ModProfiles' registry need the user's explicit OK for
  that action.
- Never write the game executable, its archives or files in the game folder
  while the game runs. Do not invent offsets: every game structure used is
  checked (type name or instruction bytes) before anything is written, and a
  mismatch disables that feature instead of guessing.
- Anything that changes the save (such as deleting investigations) must show
  what it will change, ask in game before doing it, and copy the save first.
- Local only. Do not add network packets.
- UI: same look and slider behaviour as the other mods' F9 sections (each
  repository keeps its own copy of `Slider.cs`).
- Build: `Build.cmd` (scripts\Build.ps1) with the local SDK in `.tools\dotnet`.
  Commit work in this repository (no remote; never push). Commits end with
  the Co-Authored-By line the session gives.
