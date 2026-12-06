# DRAFT: Better Continents 0.11.0 release post (Discord)

**Local file only. Never posted.** For the owner to preview; post only on "post it". Facts come from `README.src.md`, `HexiumDist/CHANGELOG.md` and
`docs/SERVER-OWNERS-0.11.0.md` (all checked against the code on 2026-11-25). No address, port or password anywhere in it.

Before it goes out, the owner decides:
- **Ping?** Default: none. (A post about a *required* update for a realm gets @here; this is a mod release, and the realm players are told to wait for their profile.)
- **Where:** suggested #mod-announcements (short pointer) and #better-worlds-chat / #wubarrk-mods-chat (full post).
- **Links:** `[HEXIUM LINK]` and `[THUNDERSTORE LINK]` are placeholders: fill them only after both pages show 0.11.0 (a fresh upload can wait for review, and a working CDN link is not a listing).
- **Windows:** the Windows tester's run is still to come, so the post says Windows is untested. Change that line only when the tester's logs say otherwise.

Each message is under Discord's 2,000-character limit (counted below).

---

## Message 1

🗺️ **BETTER CONTINENTS HITS VERSION 0.11.0!** 🗺️

⚠️ **VALHEIM 1.0.30 ONLY!** Built for the new patch (network version 42). **1.0.21 is NOT supported**: stay on 0.10.x until you update the game.

🔔 **Reminder! Do NOT update any mods!** If you play on a server with a mod profile (New Dawn and friends), wait for the server's new profile file.

**🆕 WHAT'S NEW:**
🧬 **UPGRADE A WORLD YOU ALREADY PLAY!** The upgrade core is part of Better Continents now (the old BiomeUpgrade mod is folded in: one DLL, nothing else to install). Add a new biome to your world **without changing a single block you've explored**. Dry run, confirm, restart, done. The world gets backed up automatically first.

🧊 **POLES WHERE THEY BELONG!** On stretched worlds (Expand World Size), the Deep North snow, the calm sea and the Ashlands and Deep North weather now sit at the real poles. The ground isn't touched.

🌋 **BIGGER WORLDS, BIGGER ASHLANDS!** New worlds only: the Ashlands' land and coast now grow with the world's size. Your old worlds keep their terrain, bit for bit.

🧩 **OLD MODS KEEP WORKING!** A small preloader patch (`patchers/BetterContinents.Compat.dll`) lets mods built for 1.0.21 run on 1.0.30 until they're updated (Jotunn 2.30.2, Expand World Data 1.80/1.81). Expand World Data 1.82.0 doesn't need it. On by default, switch in the config.

📦 **INSTALL THE WHOLE PACKAGE**: the plugin **and** the patcher. A mod manager does it for you.

---

## Message 2

🖥️ **SERVER OWNERS, READ THIS:**
• Server and **every player** on Valheim 1.0.30 and the same Better Continents version.
• On a world that's been upgraded, **every player needs Better Continents 0.11.0** or the gate sends them the game's "Incompatible version" screen (with Jotunn, it names Better Continents). A world with no upgrade asks nothing of anyone.
• Running a mod-list enforcer (anti-cheat)? Let it allow `BetterContinents.Compat.dll`. It lives in `BepInEx/patchers/`.
• Back up `worlds_local/<World>` before you switch versions.
• The upgrade steps are in the README, under "Adding a biome to a world you already play".

🛠️ **MOD AUTHORS:** `BiomeApi` is public: `RegisterBiome`, `CoversBiome`, `EdgeDistance`. The biome name `wastes` is registered in the colour `D99940` (the colour The Wastes by MonkeyMagicMan uses), and there's a sample map for a modded biome in the package.

🧪 **TESTED:** Linux, Valheim 1.0.30, with Expand World Data 1.82.0 and Upgrade World 1.88, on a dedicated server with a client joining. **Windows: NOT tested yet.** If you try it, tell us what you see.

📥 **DOWNLOAD:** Hexium [HEXIUM LINK] · Thunderstore [THUNDERSTORE LINK]

Valheim patched. Mod patched. Skál! 🍺
