# Version ledger: who burned which number (Better Continents 0.10.x, Better Worlds 0.11.x, BiomeUpgrade 0.1.x)

Read on 2026-11-24 from the stores' own APIs. **What makes this stale:** any upload to either store after that date. Re-check before you pick a number:

```
# Thunderstore: 200 = published, 404 = never uploaded (a version number can never be reused)
curl -s -o /dev/null -w "%{http_code}\n" https://thunderstore.io/api/experimental/package/Wubarrk/BetterContinents/<version>/
curl -s https://thunderstore.io/api/experimental/package/Wubarrk/BetterContinents/        # .latest.version_number
# Hexium: the whole catalogue as one JSON list (~20 MB), filter on full_name
curl -s https://valheim.hexium.gg/api/v1/package/ -o hexium.json     # Wubarrk-BetterContinents, RavenIronStudios-BetterWorlds
```

## Better Continents (Wubarrk-BetterContinents)

| Version | Hexium | Thunderstore | Where the source is | Notes |
|---|---|---|---|---|
| 0.9.4 | 2 Oct | 4 Oct | git tag `v0.9.4` | |
| 0.10.0 | 5 Oct | 5 Oct | tag | |
| 0.10.1, 0.10.2 | none | none | tags only | tagged, never uploaded |
| 0.10.3 | 7 Oct | 7 Oct | tag | |
| 0.10.4 | 9 Oct | 9 Oct | tag | |
| 0.10.5 | 14 Oct | none | branches `feat/0.10.5-*`, NO tag | water, waves, Tarn lakes; merged into the 0.10.7 line on 26 Oct |
| 0.10.6 | only as **0.10.6-rc.1** (14 Oct) | none | no tag, no commit | the HarmonyX / CodePages fix; plain 0.10.6 was never uploaded anywhere |
| 0.10.7 | 26 Oct | 26 Oct | tag `v0.10.7` = commit 5050f23 (git HEAD on TheWall and locally) | |
| **0.10.8** | **2 Nov** | none | **not in git**; the source is inside the published zip (`BetterContinents-source.zip`) | code change vs 0.10.7: two lines, `Version.World.DeepNorth` -> `Version.World.CheatCleanSlate` in `BetterContinents.BiomeCachePatch.cs:164` and `BetterContinents.cs:545` (minimap + alt-biome caches were never reused on a 1.0.21 world); DLL md5 0f957405931033756c5364a1ab5b5b0a |
| **0.10.9** | none | **13 Nov** | not in git | store page only: same DLL as 0.10.8; README rewritten to the new layout, website -> https://ravenirongames.com/, manifest now lists `denikson-BepInExPack_Valheim-5.4.2360` |

**Highest published on both stores: 0.10.9. Next free number: 0.11.0 (owner decision 2026-11-24; 0.10.10 is unused; Thunderstore returns 404 for BC 0.11.0 and Hexium has no 0.11.x for BC; Better Worlds' 0.11.x is a different package).** The working tree that was labelled "0.10.8" while the BiomeUpgrade host was built (DLL md5 020d8e1c...) collides with the published 0.10.8 and lacks its cache fix: it must be re-based and renumbered before anything ships.

## Better Worlds (RavenIronStudios-BetterWorlds on Hexium, Wubarrk-BetterWorlds on Thunderstore)

Hexium: 0.11.0 (20 Oct), 0.11.1, 0.11.2, 0.11.3 (21 Oct), 0.11.4 (2 Nov). Thunderstore: 0.11.0 and 0.11.2 only (0.11.1, 0.11.3, 0.11.4 return 404). The working tree is 0.11.5 (not published): **free** on both stores.

## BiomeUpgrade (wubarrk.biomeupgrade)

0.1.0, 0.1.1, 0.1.2 and 0.1.3 were internal builds of one session; nothing is published anywhere. The DLL tested in game was 0.1.3, md5 8801e1dbb7a3604eabe313e3e6537d1d. **Owner decision 2026-11-24: there is no BiomeUpgrade package.** Its source is folded into Better Continents 0.11.0 (`Upgrade/`), as "core 0.1.3-bc, protocol 3"; the standalone repository `~/WubarrkCODING/BiomeUpgrade` stays frozen as the source the fold was made from. Nothing to publish or unpublish.

## Rules that decide the next number

- Thunderstore never accepts the same `version_number` twice, and a 404 above does not make a number reusable on Hexium after it was used there. Pick a number higher than the highest of BOTH stores.
- Release policy (owner, 2026-10-18): a release is ONE zip uploaded unchanged to both stores; only alpha/beta/rc go to Hexium alone.
- Every package ships the `.pdb` that matches its DLL.
