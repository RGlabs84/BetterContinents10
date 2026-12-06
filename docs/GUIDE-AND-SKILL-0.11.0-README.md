# The Guide amendment and the AI Skill update for Better Continents 0.11.0

Made 2026-11-25 by the session rohan-3b, at the owner's request ("add an amendment to the pdf and update its ai skill doc"; he chose the
**Better Continents Guide** and the **BC AI Skill**, and a **new chapter that rebuilds the PDF**). Nothing here is in `HexiumDist/`; no build
output, no `tools/` edit, no git, nothing written to TheWall.

## What is here

| File | What it is |
|---|---|
| `GUIDE-AMENDMENT-0.11.0.md` | The new Guide chapter, *Amendment: Better Continents 0.11.0* (a 22nd chapter, after Troubleshooting and FAQ). Drop it into `v010/docs/` of the Guide's sources |
| `guide-amendment/build_pdf.py.patch` | The four edits to the Guide's `build_pdf.py`: the chapter in `STRUCTURE`, a cover line, the PDF title, the footer date |
| `ai-skill/docs/14-upgrade-and-poles.md` | New chapter 14 of the AI Skill: Valheim 1.0.30 and the whole package, settings version 13 and the Ashlands ring fixes, the upgrade core as the human's call, the painted region, the poles |
| `ai-skill/docs/about.md`, `01-the-skill.md`, `02-images-to-world.md`, `10-new-worlds.md` | Small amendments: version 13 next to 12; the saves rule extended to upgrades; the ask-once question and the check box for 0.11.x; "New in 0.11.0" |
| `ai-skill/docs/07-traps.md` | Traps 89 to 96 (the patch missing, a refused client, the upgrade's words, a rebuilt world's version, the pole settings) |
| `ai-skill/docs/b-config-reference.md` | Appendix B **regenerated** by `make_b_config.py` from this tree's `SettingsSchema.cs`: 104 settings in 14 sections (new: `[13 BetterContinents.BiomeUpgrade]`, `Mod Compatibility For Valheim 1.0.30`, the commands `bc_poles` and `bc_poleshader`) |
| `ai-skill/build_ai_skill_pdf.py.patch`, `ai-skill/make_b_config.py.patch` | Chapter 14 in the builder's `STRUCTURE`, the cover, date and metadata; and the settings-version check in `make_b_config.py` (it asserted 12; it now asserts 13, with 12 and 11) |

The built PDFs are on the Desktop, for review only: `BetterContinents-Guide-0.11.0-amendment.pdf` (145 pages) and
`BetterContinents-AI-Skill-0.11.0.pdf` (230 pages).

## How they were built

The sources live on TheWall (`BetterContinents10/.work/BetterContinents-Guide` and `.../BetterContinents-TestMaps/ai-skill`), and were
copied once with `rsync --bwlimit=20M` into the scratch tree `~/WubarrkCODING/BC-guides-0.11.0/` (the Guide, the ai-skill and the toolkit files
the PDF attaches, plus TheWall's own Python libraries in `pylibs/`: both machines are x86_64 with Python 3.14, so nothing was installed).
`build-guide.sh` and `build-skill.sh` there rebuild both, through `heavy.sh`. Two local workarounds, neither a change to the sources: the Guide's
`updated/docs/images` link (to 167 MB of the original guide's pictures, which this edition does not use) is an empty folder in the scratch tree, and
the Guide's `check.py` was run from a copy that reads this tree instead of `BetterContinents10-int`.

To ship, copy the files above into the sources on TheWall's `.work` (or build from the scratch tree), build, and wire the PDFs into
`tools/pack_hexium.py` (the BC agent's step: the packer expects `BetterContinents-Guide.pdf`, `BetterContinents-AI-Skill.pdf`, and so on).

## What was checked (PASS / FAIL / NOT ASSESSED)

| Check | Result |
|---|---|
| Guide PDF: the builder's own verification | PASS: 145 pages, outline 337 bookmarks 0 problems, 1,014 internal links 0 dangling, 0 glyphs outside the margins, 0 draft markers |
| AI Skill PDF: the builder's own verification | PASS: 230 pages, outline 219 bookmarks 0 problems, 438 internal links 0 dangling, 26 of 26 images placed, toolkit attachment complete (86 files, no WARNING) |
| Guide `check.py` on the amendment, against this tree's `config.tsv` | PASS but for two names that belong to other mods (`Biome data`: Expand World Data; `Stretch world`: Expand World Size); no unknown section, no broken link |
| `make_b_config.py --check` (the numbers the skill's prose quotes) | PASS: all hold (it failed before the edit: the prose said version 12) |
| Every setting default in the new text against `tools/golden-tests/golden/config.tsv` | PASS: `Mod Compatibility For Valheim 1.0.30`, `Built-in Wastes Rule`, `Fit Location Windows To The World Radius`, `Fix Poles On Stretched Worlds` true; `Pole Shader Swap (experimental)`, `Verbose Log` false |
| Pages looked at (cover, amendment pages 127 to 132, skill chapter 14 and the traps table) | PASS: tables, boxes and code blocks fit; the first build had a quoted chapter title, fixed |
| Commands, messages, paths in the new text | read from `Upgrade/Game/UpgradeCommand.cs`, `JoinGate.cs`, `DefaultHost.cs`, `BcUpgradeHost.cs`, `BiomeUpgradeCommands.cs`, `PoleCommands.cs`, `PoleShaderSwap.cs`, `Serialize.cs`, `WorldImport.cs`, `patcher/*.cs` |
| Anything on **Windows** | NOT ASSESSED: no part of 0.11.0 was run there; both texts say so (the only thing still NOT ASSESSED about the patcher) |
| The patcher inside a real BepInEx 5.4.2360 preloader | PASS (the BC agent's correction, checked by me in the lab's logs): the run `ded182-join` on Valheim 1.0.30 Linux: a dedicated server (BepInEx 5.4.23.6, BepInExPack 5.4.2360) loaded `BetterContinents.Compat` in the real preloader, 0 `MissingMethodException` in the server log and in the client log, both members added, Jotunn 2.30.2 at 3 call sites and The Wastes 0.0.1 at 8 named, a pure client joined in 49 s. Both texts say so; skill chapter 14 and trap 89 quote that log |
| **AI Skill appendix C and the numbers of its chapters 3 and 5** (game data) | NOT ASSESSED for Valheim 1.0.30: the data was extracted from 1.0.15 and not re-extracted; the skill says so (about.md, chapter 14) |
| The Ashlands measurements in the skill on a version 13 world of another size | NOT ASSESSED: chapter 14 tells the agent to measure again |
| That `biomeupgrade confirm`'s backup restores cleanly | NOT ASSESSED: chapter 14 says the copy is there to restore from and that a restore was not tested |
| "Tested on Valheim 1.0.30 on Linux: Expand World Data 1.82.0 and Upgrade World 1.88" | taken from the BC agent's message and `WastesWorldLab/results/REHEARSAL-bc.md`; not re-run here |

## Things in the code that the new text had to work around

- The in-game descriptions of `Pole Shader Swap (experimental)` and `Mod Compatibility For Valheim 1.0.30` in `SettingsSchema.cs` were stale when this
  was first written. The owner ordered a text-only rebuild (rc9), `SettingsSchema.cs` now has the new text, and appendix B was generated from it
  (0 hits of the old folder or tool, the cache folder `BepInEx/cache/BetterContinents/poleshaders` and "nothing is made on a dedicated server" present). The new
  text here follows the code and quotes nothing of the old descriptions.
- `stage-into-gale.sh` (the skill's staging script) copies only `BetterContinents.dll` and the config: it does **not** copy `patchers/`. Chapter 14 says so,
  and tells the agent to copy `patchers/BetterContinents.Compat.dll` itself. The script is not changed.
- Appendix B's console-command table does not list `biomeupgrade` or `bc upgrade` (they are registered outside `DebugUtils*.cs`, which the generator scans);
  chapter 14 and the amendment document them.
