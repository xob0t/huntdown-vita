# PS Vita Trophies

Huntdown on PS Vita ships a local PS Vita trophy set (`HUNT00001_00`, `large` policy: 1 Platinum + 19 trophies, 960 points) powered by `vita-port-kit`'s trophy packer (`vitakit.trophies`), native plugin (`HuntTrophy.suprx`), and managed runtime (`kit:compat/Trophies.cs` + `kit:compat/PowerWatch.cs`).

## Requirements on PS Vita

- **PS Vita on retail firmware (HENkaku / Ensō)**: install the [NoTrpDrm](https://github.com/Rinnegatamante/NoTrpDrm) taiHEN plugin under `*main` in `ur0:tai/config.txt` and reboot.
  - NoTrpDrm disables the firmware's NP communication-signature check and `TROPHY.TRP` signature check so unsigned homebrew trophy packs work.
  - **NoNpDrm is not a substitute** — it does not patch trophy signature checks.
  - Without NoTrpDrm, trophy setup fails with `0x8055160c` or `0x80551617`; `HuntCompat.Trophies` logs one `HUNT_TROPHY disabled: ...` line and disables trophies for the session so gameplay is unaffected.
- **Vita3K**: accepts unsigned trophy packs directly with no plugin required.
- **Local-only / PSN caution**: homebrew trophy sets are not registered on Sony's servers. Treat them as local-only and do not sync a console containing homebrew trophy databases with a live PlayStation Network account.

## What is mapped

All 19 Steam achievements for app `598550` (whose Steam API names `mercenary`..`everlastingpatience` match Huntdown's `Achievement` enum `1..19` and Steam's `Achievements.achievementIDs[0..18]`) are fetched at build time into `work/trophies/cache/` and paired with the Platinum trophy (`id = 0`, *Huntdown Platinum*, unlocked automatically by the PS Vita firmware when trophies `1..19` are unlocked).

- **`port.toml [trophies]`** sets `policy = "large"` and `[trophies.platinum]`. Trophy grades are fitted deterministically from Steam's global unlock percentages by `vitakit.trophies.fit_grades` into Sony's `large` point budget (950–1,050 points; 8 Gold + 5 Silver + 6 Bronze = 960 points).
- **`trophies.lock`** locks the key→ID order (`mercenary` = `1` through `everlastingpatience` = `19`, matching `Achievement` enum values `1..19`).
- Achievement names, descriptions, hidden flags, global unlock percentages, and icons are fetched from Steam on the user's machine at build time and are not committed or redistributed by this repository.

**Keep IDs stable once shipped:** the PS Vita trophy database indexes unlocks by integer `id` (`0..127`), not by key.

### Icons

No trophy PNGs are committed in this repository; resolved icons are written into `work/trophies/resolved/` at build time:

- **Trophies `1..19` (`TROP001.PNG`..`TROP019.PNG`, 240×240 RGBA)**: fetched from Steam's public achievement icon CDN and resized with Lanczos resampling.
- **Set banner (`ICON0.PNG`, 320×176 RGBA)**: composed from the game's LiveArea/store art (`work/livearea/store/capsule.jpg`) fetched at build time.
- **Platinum (`TROP000.PNG`, 240×240 RGBA) and offline fallbacks**: drawn deterministically at build time by `vitakit.trophy_icons`. Offline builds with no cache fall back to generated placeholders and `port.toml`/`trophies.lock` text with a clear log line instead of failing.

## How it is wired

1. **Rewriter pass (`RouteAchievements` in `tools/downgrade/rewriter/Patches.cs`, registered in `tools/downgrade/DowngradeAssemblies.cs`)**:
   - Every achievement unlock in both the Steam and GOG builds calls `GameData.UnlockAchievement(Achievement inAchievementID, uint inPercentage = 100u)`.
   - `RouteAchievements` verifies that the `Achievement` enum matches the expected 19 `Int32` values (`NormalMaxed = 1`..`DontSkip = 19`) and replaces `GameData.UnlockAchievement`'s body with a call to `HuntCompat.Achievements.Unlock((int)inAchievementID, inPercentage)`.
   - This handles both Steam and GOG releases identically: GOG leaves `GameData.achievements` null and stubs `Achievements` without `achievementIDs`, while Steam's `SteamManager.Initialized` is always `false` with `Recovered.Firstpass` stubbed.
   - `HuntCompat.Achievements.Unlock` (`tools/downgrade/compat/Achievements.cs`) enforces the game's `inPercentage >= 100` threshold (used by `NormalMaxed`, `HardMaxed`, `BadassMaxed`, and `SecretsFound` for partial progress) and forwards the mapped Steam API key to `HuntCompat.Trophies.Unlock`.
   - On Windows builds, `HuntCompat.Trophies.Unlock` is a no-op.
2. **Compat library (`HuntCompat.dll`)**:
   - Compiles `kit:compat/Trophies.cs` and `compat/Achievements.cs` alongside `kit:compat/PowerWatch.cs` (rendered with `Hunt` names from `port.toml [assets]`).
   - `Diag.PortModules()` (`tools/downgrade/compat/Diag.cs`, called from `kit:compat/Diag.cs`'s `Diag.Install()`) runs `Guard("Trophies", Trophies.Install)` after `PowerWatch` and `Clock`.
   - Passing `-hunt-trophies off` in `ux0:data/hunt/args.txt` disables trophy initialization and unlocks for a test run.
3. **Build outputs**:
   - `sce_sys/trophy/HUNT00001_00/TROPHY.TRP` — v2 unencrypted trophy pack.
   - `Media/Plugins/trophies.tsv` — runtime key-to-ID map (`np_comm_id\tHUNT00001_00`, then `<id>\t<key>`).
   - `Media/Plugins/HuntTrophy.suprx` and `HuntTrophy.suprx.b.suprx` — native PRX wrapping `SceNpTrophy` and `SceNpTrophySetupDialog`.
   - `ApplicationInfo.cpp` (`vitakit.builder`) / `PlayerSettings.PSVita` (`--unity` editor build) sets `HUNT00001_00` and the trophy pack path. `NP_COMMUNICATION_ID` is intentionally omitted from `sce_sys/param.sfo`.

## Testing

### Local checks (no console)

```powershell
# Populate Steam cache (work/trophies/cache/), build TROPHY.TRP + trophies.tsv, and verify (including psp2pubcmd)
uv run python -m vitakit.trophies fetch
uv run python -m vitakit.trophies build
uv run python -m vitakit.trophies verify work/trophies/TROPHY.TRP

# Full PS Vita build (runs fetch+build automatically, plus HuntTrophy.suprx)
uv run build.py
```

### Vita3K and console verification checklist

1. **Setup dialog**: launch a freshly installed VPK; confirm the system trophy setup dialog runs once on first boot, logs `HUNT_TROPHY setup started (HUNT00001_00, 19 mapped)` followed by `HUNT_TROPHY ready (HUNT00001_00, <N> already unlocked)`, and registers **Huntdown** in the Trophies app with `icon0.png` and 20 entries.
2. **Unlock toast**: trigger an achievement in gameplay (e.g. `icandobetter` — press Retry after completing a level, or `playfetch` — kill a dog with a grenade); confirm the PS Vita trophy notification toast appears and `HUNT_TROPHY unlocked #0XX (<key>)` is logged.
3. **Partial progress threshold**: collect fewer than 5 secrets or finish one level on Normal; confirm `SecretsFound` / `NormalMaxed` do not unlock until `inPercentage >= 100`.
4. **Platinum**: unlock all 19 regular trophies (`1..19`) and confirm the firmware automatically awards trophy `#000` (*Huntdown Platinum*).
5. **Without NoTrpDrm (retail PS Vita only)**: launch with NoTrpDrm disabled; confirm setup fails gracefully with `0x8055160c` or `0x80551617`, logs one `HUNT_TROPHY disabled: ... (install NoTrpDrm under *main for retail firmware)` line, and gameplay continues normally.
6. **Opt-out flag**: launch with `-hunt-trophies off` in `ux0:data/hunt/args.txt` and confirm `HUNT_TROPHY disabled: -hunt-trophies off` is logged.
