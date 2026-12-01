"""Translate the installed PC build of Huntdown (Unity 2019.4) into a Unity 2018.2 project and a
PS Vita player.

    uv run tools/downgrade/pipeline.py rip

Stages, each runnable alone:
  rip      AssetRipper exports the game as a project serialized for the target version.
  code     Rewrite the game's assemblies for the target (DowngradeAssemblies.cs, HuntCompat) into
           work/assemblies-<version>[-vita], from the game's Managed folder; prints what does not resolve.
  link     Run Unity's linker on the rewritten assemblies (after code), as the editor's IL2CPP build
           would, without the editor: reports in seconds what the build reports after every scene.
  loadcheck  Load every type of the rewritten assemblies and compile every method on the target's Mono
           (needs a Windows player): what Mono 2018 rejects, in seconds.
  project  Assemble work/hunt-<version>[-vita]: the export with the rewritten assemblies, decompiled
           shaders over AssetRipper's dummies, the asset rules (asset_rules() below) and the build script.
  build    Build the player into builds/hunt-<version>[-vita]. The PS Vita player is built without
           running Unity (vita-port-kit's builder: no editor, no license, no import); --unity, and every
           Windows player, imports the project and builds it with the Unity editor in batch mode (the
           editor's PS Vita player into builds/hunt-<version>-vita-unity).
  package  PS Vita: turn the build into builds/hunt-<version>-vita[-unity].vpk, with the LiveArea art
           (port.toml's [livearea] tables).
  quickcode  PS Vita, after a full editor build (build --unity): rewrite the assemblies and rebuild only the
           IL2CPP module and metadata in builds/hunt-<version>-vita-unity, replaying the build's linker
           and IL2CPP steps (minutes, not the editor's half hour). For code changes; then vita.py sync
           --build builds/hunt-<version>-vita-unity. For the builder's build, project then
           tools/builder/il2cpp.py rebuilds just the code module.

The stages are vita-port-kit's (vitakit.downgrade.pipeline.Pipeline); this file names Huntdown's parts: its C#
sources, the assemblies it rewrites and stubs, and its asset rules. HUNT_* environment variables switch parts of the
stages on and off (the kit's HUNT_GFX_JOBS and HUNT_PROF below; docs/build.md).

The game installation is only read. Outputs go to work/, builds/ and artifacts/.
"""

import sys
from pathlib import Path

from vitakit import common
from vitakit.downgrade.pipeline import Pipeline, Rule, link_xml_rule
from vitakit.downgrade.rules import project, shaders, sprites

sys.path.insert(0, str(Path(__file__).resolve().parent))
import asset_rules
from bundle_rules import bundle_overlay

# 1: the game's frame methods timed, for HUNT_PROF lines in the log (rewriter ProfileFrameMethods, compat/Prof.cs). A
# build to measure with, not to play: each timed call costs a little.
common.add_switches({'HUNT_PROF': common.Switch('code', '0 1', '0', '0')}, before='HUNT_GFX_JOBS')


class Huntdown(Pipeline):
    # HuntCompat's sources in compile order: 'kit:' marks the kit's file, beside Huntdown's remainder of it where the
    # same path follows; the others are Huntdown's own (Clock.cs, PowerWatch.cs and ProbeFiles.cs among them: PR #15's
    # sleep-and-resume hold and log writer, which landed after the kit's copies were extracted).
    compat_parts = [
        'kit:Compat2018.cs',
        'kit:compat/ApiShims.cs',
        'kit:compat/Video.cs',
        'compat/ProbeFiles.cs',
        'kit:compat/Helpers.cs',
        'kit:compat/Diag.cs',
        'compat/Diag.cs',
        'kit:compat/Window.cs',
        'kit:compat/Saves.cs',
        'compat/Saves.cs',
        'kit:compat/RewiredPlatform.cs',
        'kit:compat/RewriterRuntime.cs',
        'compat/PowerWatch.cs',
        'compat/Clock.cs',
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
    compat_modules = [
        'UIModule',
        'AssetBundleModule',
        'TextRenderingModule',
        'AudioModule',
        'VideoModule',
        'ScreenCaptureModule',
        'ImageConversionModule',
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
    # unity/BuildUtil.cs and unity/DowngradeBuild.cs are Huntdown's remainders of the kit's.
    kit_editor_scripts = ['unity/BuildUtil.cs', 'unity/DowngradeBuild.cs']
    # The roots: the game's code, and the plugins its assets reference (scenes, prefabs and assets name their
    # scripts' assemblies by GUID; counted in the export of the Steam release). '-': the PS4 version's leftovers,
    # which nothing on PC calls.
    roots = ['Assembly-CSharp', 'Assembly-CSharp-firstpass', 'Rewired_Core', '-SonyNP', '-SonyPS4SaveData']
    # GOG's release has no Steamworks.NET (Assembly-CSharp-firstpass), so nothing to rewrite or stub there.
    optional_roots = {'Assembly-CSharp-firstpass'}
    optional_stubs = {'Recovered.Firstpass': 'Assembly-CSharp-firstpass'}
    # Steamworks.NET (Assembly-CSharp-firstpass, renamed Recovered.Firstpass) stubbed on every player: unstubbed, a
    # player started outside Steam asked Steam to start the game and quit (SteamAPI.RestartAppIfNecessary), and the
    # Windows test players signed in to the user's Steam account.
    stubbed_on = {'vita': ['Recovered.Firstpass'], 'windows': ['Recovered.Firstpass']}
    # The renamed game assemblies keep their originals' .meta, so the scripts' references stay valid.
    assembly_names = {'Recovered.Huntdown': 'Assembly-CSharp', 'Recovered.Firstpass': 'Assembly-CSharp-firstpass'}
    native_plugins_built = {'clock': []}  # the kit's clock: HuntClock.suprx and its bootstrap
    # A stage run outside lock.py run warns, as Huntdown's pipeline did, instead of taking the lock itself.
    take_lock = False

    def link_xml(self, assemblies, platform):
        return project.link_xml(assemblies, platform, asset_rules.PLATFORM_LINK_PRESERVE, asset_rules.PLATFORM_LINKED)

    def asset_rules(self):
        return [
            Rule('shader', lambda c: shaders.shader_overlay(c.exported, c.game, c.version)),
            Rule(
                'settings',
                lambda c: project.settings_overlay(
                    c.exported,
                    c.platform,
                    platform_player=asset_rules.PLATFORM_SETTING_RULES,
                    platform_audio=asset_rules.PLATFORM_AUDIO_RULES,
                ),
            ),
            # Rewired's DirectInput; not Steam's, which the stubbed Steamworks never loads.
            Rule('native plugin', lambda c: project.native_plugin_overlay(c.game), platforms=('windows',)),
            Rule('audio', lambda c: asset_rules.audio_overlay(c.exported, c.platform)),
            # The game ships 695 of its 707 textures uncompressed and copies glyphs between them on the GPU.
            Rule('texture compression', lambda c: project.texture_compression_overlay(c.exported, c.overlay, 650)),
            Rule('sprite', lambda c: sprites.sprite_overlay(c.exported, c.game, c.overlay, (290, 16000, 280))),
            Rule('rewired vita', lambda c: asset_rules.rewired_vita_overlay(c.exported, c.overlay, c.platform)),
            link_xml_rule(self.link_xml),
            Rule('bundle', lambda c: bundle_overlay(c.exported, c.game)),  # a set: the exported paths left out
        ]


Huntdown.__doc__ = __doc__  # the command line's help
PIPELINE = Huntdown()

if __name__ == '__main__':
    PIPELINE.main()
