# Moving Huntdown onto vita-port-kit

Copied from `vita-port-kit`'s `docs/migration.md` (Huntdown section), with notes at the end for changes made during the migration.

## Huntdown (huntdown-vita)

### port.toml

```toml
[game]
name = "Huntdown"
slug = "hunt"
exe = "Huntdown.exe"
steam_folder = "Huntdown"
steam_app_id = "598550"
gog_folder = "Huntdown"
env_prefix = "HUNT"
source_unity = "2019.4.13f1"

[target]
unity = "2018.2.19f1"

[assets]
prefix = "Hunt"
game_assembly = "Recovered.Huntdown"

[builder]
content_id = "IV0000-HUNT00001_00-HUNTDOWNVITA0000"
hooks = "tools/builder/port_hooks.py"

[downgrade]
desktop = "huntdown-runs"

[vita]
title_id = "HUNT00001"
saves_folder = "Huntdown"
host_fallbacks = ["CROW_VITA_HOST", "DRIFTER_VITA_HOST"]

[setup]
# vita = "builder" (the default)

[paths]
# the defaults

[doctor]
gog_id = "2094700167"

[doctor.game_code]
"7b7ac53688cd800ac17af81f43b8ee6b4ad5fd6290dbfd421ac64e3640350251" = "Steam build 20193748"
"96522877e41a100c6fb05725c334a112a785388f5c41db9495bb3f38b8584aa0" = "GOG 1.227"

[livearea.sources]
"capsule.jpg" = ["capsule_616x353.jpg", "072ff3ababff7de8d5d3223f1ed05a9ef20a9fc05f91dfa3f695bf4258758254"]
"library.jpg" = ["library_600x900_2x.jpg", "4dcba96a234acec3307cbff5eb76f0cd26beb5b114da05b54fe7e39b7edd3ad0"]
"hero.jpg" = ["library_hero.jpg", "87a0609d669fd8ea470d0e601e7d9292d7f6afdc3eab7df77c5f9af1fda98bde"]
"logo_2x.png" = ["logo_2x.png", "ff64e22787882e5a7c64f5386e1bcaa8811ef3bbfd28a6442c9d32f88e280ce4"]

[livearea.images]
"icon0.png" = { source = "library.jpg", crop = [225, 240, 355, 370] }
"bg0.png" = { source = "hero.jpg" }
"gate.png" = { source = "logo_2x.png", logo = 0.92 }
"pic0.png" = { source = "capsule.jpg" }
```

### pyproject.toml

Pinned to the published kit commit in `[tool.uv.sources]`:

```toml
[tool.uv.sources]
vitakit = { git = "https://github.com/xob0t/vita-port-kit", rev = "50dc0dca26a2559b47fbb786d4bf83ce2d143b30" }
```

To test against a local checkout of the kit without changing the pin, pass `--with-editable <kit checkout>` to `uv run`.

### Shims and modules

- Shims for `tools/setup.py`, `build.py`, `lock.py`, `vita.py`, `drive.py`, `run_player.py`, `livearea.py`; `doctor.py`, `progress.py`, `winapi.py` deleted.

### tools/downgrade: C#, C, patches and scripts

Counts: 34 deleted (a), 0 deleted with a define or opt-in (b), 12 kept (c), 7 split (d).

- Deleted, the kit's rendered copy replaces it: `Compat2018.cs`, `LoadCheck.cs`, `SerializedLayout.cs`, `StubAssembly.cs`, `compat/ApiShims.cs`, `compat/Clips.cs`, `compat/Clock.cs`, `compat/Fades.cs`, `compat/Gc.cs`, `compat/Helpers.cs`, `compat/LoadTimer.cs`, `compat/Offline.cs`, `compat/Phases.cs`, `compat/PowerWatch.cs`, `compat/Prof.cs`, `compat/RewiredInput.cs`, `compat/RewiredPlatform.cs`, `compat/RewiredTrim.cs`, `compat/RewriterRuntime.cs`, `compat/Settings.cs`, `compat/SpriteBench.cs`, `compat/TouchInput.cs`, `compat/Video.cs`, `compat/Window.cs`, `mute_players.ps1`, `native/clock/build.py`, `native/clock/clock.c`, `native/clock/threads.c`, `patches/uscsandbox-staterefs.patch`, `patches/uscsandbox-swizzle.patch`, `patches/uscsandbox-tiers.patch`, `rewriter/Redirect.cs`, `rewriter/Runtime.cs`, `rewriter/Stack.cs`.
- Deleted, and the pipeline passes something instead: none (`compat/Clock.cs` and `compat/PowerWatch.cs` compile from `kit:compat/PowerWatch.cs` and `kit:compat/Clock.cs` with no `compat_defines`).
- Kept: `compat/AudioLog.cs`, `compat/DelayedPlay.cs`, `compat/EffectBatch.cs`, `compat/FrameRate.cs`, `compat/LevelAssets.cs`, `compat/LevelJump.cs`, `compat/Menus.cs`, `compat/MixVolume.cs`, `compat/Pools.cs`, `compat/Preload.cs`, `compat/RewiredDirect.cs`, `compat/View.cs`.
- Split, the kit's file plus the port's remainder from `docs/port-remainders/huntdown-vita/tools/downgrade/` at the same path:
  - `DowngradeAssemblies.cs`: kit `DowngradeAssemblies.cs`, remainder `DowngradeAssemblies.cs`
  - `compat/Diag.cs`: kit `compat/Diag.cs`, remainder `compat/Diag.cs`
  - `compat/ProbeFiles.cs`: kit `compat/ProbeFiles.cs`, remainder `compat/ProbeFiles.cs`
  - `compat/Saves.cs`: kit `compat/Saves.cs`, remainder `compat/Saves.cs`
  - `rewriter/Patches.cs`: kit `rewriter/Patches.cs`, remainder `rewriter/Patches.cs`
  - `unity/BuildUtil.cs`: kit `unity/BuildUtil.cs`, remainder `unity/BuildUtil.cs`
  - `unity/DowngradeBuild.cs`: kit `unity/DowngradeBuild.cs`, remainder `unity/DowngradeBuild.cs`
- StubAssembly, SerializedLayout and LoadCheck compile from the kit's files (`source()`), with no defines.

### tools/builder

- Deletes all of `tools/builder` (56 files).
- Hooks: `finish` and `package` (`tools/builder/port_hooks.py`).

### Pipeline subclass

The kit's engine is Huntdown's pipeline; docs/downgrade.md's example is its subclass. With the kit's files:

```python
common.add_switches({'HUNT_PROF': common.Switch('code', '0 1', '0', '0')}, before='HUNT_GFX_JOBS')


class Huntdown(Pipeline):
    compat_parts = [
        'kit:Compat2018.cs',
        'kit:compat/ApiShims.cs',
        'kit:compat/Video.cs',
        'kit:compat/ProbeFiles.cs',
        'compat/ProbeFiles.cs',
        'kit:compat/Helpers.cs',
        'kit:compat/Diag.cs',
        'compat/Diag.cs',
        'kit:compat/Window.cs',
        'kit:compat/Saves.cs',
        'compat/Saves.cs',
        'kit:compat/RewiredPlatform.cs',
        'kit:compat/RewriterRuntime.cs',
        'kit:compat/PowerWatch.cs',
        'kit:compat/Clock.cs',
        'kit:compat/Settings.cs',
        'kit:compat/Offline.cs',
        'compat/FrameRate.cs',
        'compat/Menus.cs',
        'kit:compat/SpriteBench.cs',
        'compat/EffectBatch.cs',
        'compat/View.cs',
        'compat/Preload.cs',
        'kit:compat/LoadTimer.cs',
        'compat/LevelJump.cs',
        'kit:compat/Clips.cs',
        'kit:compat/Prof.cs',
        'compat/Pools.cs',
        'kit:compat/Gc.cs',
        'compat/LevelAssets.cs',
        'kit:compat/TouchInput.cs',
        'kit:compat/Fades.cs',
        'kit:compat/Phases.cs',
        'kit:compat/RewiredTrim.cs',
        'kit:compat/RewiredInput.cs',
        'compat/RewiredDirect.cs',
        'compat/AudioLog.cs',
        'compat/DelayedPlay.cs',
        'compat/MixVolume.cs',
    ]
    rewriter_parts = [
        'kit:DowngradeAssemblies.cs',
        'DowngradeAssemblies.cs',
        'kit:rewriter/Redirect.cs',
        'kit:rewriter/Runtime.cs',
        'kit:rewriter/Patches.cs',
        'rewriter/Patches.cs',
        'kit:rewriter/Stack.cs',
    ]
    kit_editor_scripts = ['unity/BuildUtil.cs', 'unity/DowngradeBuild.cs']
    compat_modules = ['UIModule', 'AssetBundleModule', ...]  # its COMPAT_MODULES
    roots = ['Assembly-CSharp', 'Assembly-CSharp-firstpass', 'Rewired_Core', '-SonyNP', '-SonyPS4SaveData']
    optional_roots = {'Assembly-CSharp-firstpass'}  # the GOG release has no Steamworks.NET
    optional_stubs = {'Recovered.Firstpass': 'Assembly-CSharp-firstpass'}
    stubbed_on = {'vita': ['Recovered.Firstpass'], 'windows': ['Recovered.Firstpass']}
    assembly_names = {'Recovered.Huntdown': 'Assembly-CSharp', 'Recovered.Firstpass': 'Assembly-CSharp-firstpass'}
    native_plugins_built = {'clock': []}  # HuntClock.suprx and its bootstrap
    take_lock = False  # only to keep the old warn-only check

    def link_xml(self, assemblies, platform): ...  # asset_rules' tables, project.link_xml
    def asset_rules(self): ...  # docs/downgrade.md's list
```

### Stays in the port

- Stays in the port: asset_rules (audio, Rewired maps, its settings tables), bundle_rules, sprite_rules' call (`sprites.sprite_overlay(..., expected=(290, 16000, 280))`), shader_rules' call (the kit's `shader_overlay` as it is).

### What behaves differently

- The builder: T2D's and Rubinite's fixes (docs/builder.md): Resources' references in resources.assets, 16-byte vertex streams, no generic script fields but List and ExposedReference, native struct trees, methods.xml for UnityEvents, sampler defaults, RGBA4444 and mipmaps, forceToMono and the 32 kHz override, the audio and texture caches, the code module's stamp over the tools and its sanity check, the IL2CPP path check before the data.
- The C#: broforce's log writer retry, Video's cleared target, the Prof line's header, the clock keeper from its own method, broforce's generic interface forwarding, "DOWNGRADE_BUNDLES none" instead of a failure.

## Notes from the migration

Changes made during the migration and after pinning the published kit (`50dc0dca`):

- **Kit pin**: `pyproject.toml` pins `vitakit` to `https://github.com/xob0t/vita-port-kit` at rev `50dc0dca26a2559b47fbb786d4bf83ce2d143b30` (replacing the temporary local editable path source used before publication).
- **PR #15 (sleep and resume, `fdf3506`) and PR #16 (setup hardening, `8d82e7d`)**: PR #16 is carried by the published kit, and Huntdown drops its port-side `compat/Clock.cs` and `compat/PowerWatch.cs` in favour of `kit:compat/PowerWatch.cs` and `kit:compat/Clock.cs` (without `VITAKIT_CLOCK_NO_HOLD`), installs PowerWatch via `Guard("PowerWatch", PowerWatch.Install)` before `Clock.Install` in `compat/Diag.cs`, and replaces its full `compat/ProbeFiles.cs` with `kit:compat/ProbeFiles.cs` plus a `compat/ProbeFiles.cs` remainder holding only `PortTitle` (`"Huntdown"`). Sleep/resume behaviour changes relative to PR #15 until a separate kit fix restores PR #15's `sceRtcGetCurrentTick` RTC wake check and `Epoch` guard into `PowerWatch`/`Clock`: the pinned kit (`50dc0dca`) uses Unity's pause/focus events (`Stopwatch` settle hold) paired with a per-clock consecutive off-target settle wait (`MaxFailures = 3`, plus `[NoInlining] Start()` to keep Windows players from probing `HuntClock`), and sleep/resume needs a console test. `kit:compat/ProbeFiles.cs` retries failed writes every 250 ms (up to 60 s) and adds `-hunt-alive` and `Direct()`.
- **`[doctor] python_modules`**: dropped from `port.toml` because the published kit's default list no longer requires PyAV (`av`).
- **Release ZIP version**: added `VERSION` (`$Format:%(describe:tags=true,match=v[0-9]*)$`), `VERSION export-subst` in `.gitattributes`, and `fetch-depth: 0` in `.github/workflows/release.yml` so `git archive` release ZIPs carry the release tag and report `APP_VER` (e.g. `01.23` from `v1.2.3`) instead of falling back to `01.00`.
- **Shared console lock and `[vita] host_fallbacks`**: `vitakit.downgrade.lock` moved the shared `vita-device` lock from `%USERPROFILE%\.t3\vita-device.lock` to `%LOCALAPPDATA%\vita-port-kit\vita-device.lock` (`VITA_DEVICE_LOCK` overrides it). Per-port `*_VITA_HOST` fallbacks moved to `port.toml`: `[vita] host_fallbacks = ["CROW_VITA_HOST", "DRIFTER_VITA_HOST"]` preserves Huntdown's fallback order after `HUNT_VITA_HOST` and `VITA_HOST`.
- **`tools/downgrade/drive.py` and `tools/builder/` shims**: Huntdown never had `tools/downgrade/drive.py`, so no shim was added for it. `tools/builder/make.py`, `tools/builder/build.py`, and `tools/builder/il2cpp.py` are kept as thin shims because Huntdown's docs (`docs/build.md`, `docs/builder.md`, `docs/vita.md`) invoke them by path.
