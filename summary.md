# Hexcom: read this first

Turn-based sci-fi squad tactics, desktop, Godot 4.7.2 .NET for the picture and an engine-free C# rules library.

**Current goal (Jeff, 2027-01-01): one solid raid that feels close to classic XCOM 2**, with enemies that behave like people.
A free camera above a visible hex grid, our turn and then theirs, half and full cover, AP kept, enemies shared by the squad, a
photorealistic picture, action shots. The game before (his own eyes, initiative, walking by hand) is on tag `tonight-joined-14h`. No campaign yet.

| Read | For |
|---|---|
| [docs/design.md](docs/design.md) | **what the game is now**: every rule, decided or proposed. It wins over anything older |
| [docs/look.md](docs/look.md) | **photorealism, the current focus**: how it should look, sound and move |
| [docs/state.md](docs/state.md) | where it stands today, what is open, what Jeff has to judge |
| [docs/build.md](docs/build.md) | how the code is split, who owns which files, how to build, test and take pictures |
| [README.md](README.md) | running it, controls, capture flags |
| [docs/history.md](docs/history.md) | the old summary: take 2's first months and version 1. Reference only; do not read it all |
| `art/characters/sgt_morgan/CLAUDE.md` | the photoreal soldier. Paused by Jeff, "good enough for now" |

Version 1 (a complete, tested rules library with reactions, awareness and AI) is on tag `v1-final`:
`git show v1-final:src/Hexcom.Core/Reactions/ReactionWindow.cs`. Borrow from it freely, but it was built for
2 m hexes, corner-to-corner walls and stealth first, none of which hold now.

## Standing rules

- **The rules library never references Godot.** What the screen shows and what the AI reads come from the same public
  queries. The AI never reads what its soldiers could not know.
- **Check every visual change with a picture you have opened and looked at**, never a claim.
- Test and capture windows never open on Jeff's main monitor (the primary one). See docs/build.md.
- Stop only processes whose exact PID you started. `cnc_sender.py` is Jeff's machine controller: never touch it.
- British spelling. Doc comments say why. Test names are sentences about behaviour. Balance numbers live in config records.
- Nothing paid. Never commit or print the usage token (`.claude/settings.local.json`, `.codex/`).
- Push back on doubtful ideas with reasons. Use they/them for Jeff.
- Keep these documents short. Replace what is out of date; do not append.
