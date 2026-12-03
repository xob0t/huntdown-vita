using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// Huntdown's part of Diag (the kit's compat/Diag.cs has the probe): its modules, flags help, the census, and the game's input (Rewired, RewiredDirect).
// Part of HuntCompat; see Compat2018.cs.
namespace HuntCompat
{
    public partial class Diag
    {
        const string Help =
            "-hunt-scene <name>       load this scene (a build scene's name) 2 s after the first scene loaded\n" +
            "-hunt-heartbeat <s>      every s seconds, log frame times, GC and memory, visible renderers and lights\n" +
            "-hunt-quit-after <s>     quit s seconds after the probe starts\n" +
            "-hunt-shot <s> <path>    save a screenshot s seconds after the last scene load\n" +
            "-hunt-shots <s> <prefix> [after]  a screenshot every s seconds, <prefix>-<seconds>.png, from after seconds on (default 0),\n" +
            "                         for what a run shows over time (each takes ~0.6 s on the PS Vita)\n" +
            "-hunt-no-vsync           vSyncCount 0 and no frame cap, for unsynchronized frame times\n" +
            "-hunt-visible-top        with -hunt-heartbeat, the visible renderers by name and sorting layer (HUNT_VISIBLE), and\n" +
            "                         the screen they cover by name, layer and shader (HUNT_COVER; cover= is the sum)\n" +
            "-hunt-input-log          each joystick button Unity reports pressed or released (HUNT_INPUT)\n" +
            "-hunt-mute               no sound (AudioListener.volume 0, kept there), for test runs on a PC in use\n" +
            "-hunt-stall-dump <s>     crash the player when a frame has taken s seconds, for a core dump with the main thread's stack\n" +
            "-hunt-stall-after <t>    with -hunt-stall-dump, only frames that start t seconds or more after startup (skips earlier stalls)\n" +
            "-hunt-stall-from render  with -hunt-stall-dump, time from just before the engine renders (Application.onBeforeRender), not\n" +
            "                         from Diag's Update: a dump some ms later samples the rendering, not the next frame's scripts\n" +
            "-hunt-census <s>         every s seconds, a HUNT_CENSUS line: the loaded textures, meshes, sprites, clips, materials,\n" +
            "                         GameObjects and AssetBundles, counted (and the textures' and meshes' sizes), runtime-made\n" +
            "                         textures (no name) apart, for what leaks across restarts (takes some ms each time)\n" +
            "-hunt-find <regex> <s>   s seconds after each scene load, log every renderer (active or not) whose hierarchy path matches\n" +
            "                         the regex: active, enabled, isVisible, bounds, mesh, materials and shaders (HUNT_FIND), for\n" +
            "                         what looks missing in play";

        static float census = -1f, lastCensus;

        static partial void PortHelp(ref string help)
        {
            help = Help;
        }

        static partial void PortAllocated(ref long bytes)
        {
            bytes = Gc.Allocated();
        }

        static partial void PortModules()
        {
            Guard("PowerWatch", PowerWatch.Install);  // sleep and resume: when the clock keeper holds off (PowerWatch.cs)
            Guard("Clock", Clock.Install);
            Guard("Trophies", Trophies.Install);  // PS Vita trophies (kit:compat/Trophies.cs, HuntTrophy.suprx), after PowerWatch
            Guard("Preload", Preload.Start);  // the menus' sheets read ahead (Preload.cs; PS Vita default)
            Guard("Gc", Gc.Install);  // the garbage collector held for safe points (Gc.cs; PS Vita default)
            Guard("Phases", Phases.Install);  // -hunt-phases: the player loop's steps timed (Phases.cs)
            Guard("RewiredTrim", RewiredTrim.Install);  // -hunt-rewired: Rewired's keyboard and mouse (RewiredTrim.cs)
            Guard("SpriteBench", SpriteBench.Install);  // -hunt-sprite-bench: what a sprite costs (SpriteBench.cs)
            Guard("AudioLog", AudioLog.Install);  // -hunt-audio-log <s>: the game's music and weapon sources (AudioLog.cs)
        }

        static partial void PortFlags()
        {
            census = HuntFlags.Number(args, "-hunt-census", -1f);
        }

        partial void PortHeartbeatChecked(float now)
        {
            if (census > 0f && now - lastCensus >= census)
            {
                lastCensus = now;
                Census(now - started);
            }
        }

        partial void PortBeatReports(float now)
        {
            string profile = Prof.Report(frames);  // a HUNT_PROF=1 build's timings (compat/Prof.cs)
            if (profile != null) Debug.Log(profile);
            string phases = Phases.Report(frames);  // -hunt-phases (compat/Phases.cs)
            if (phases != null) Debug.Log(phases);
        }

        // -hunt-input-log: also each of the game's Rewired actions player 1 starts (Rewired_Core, read by reflection: HuntCompat
        // doesn't reference it), as HUNT_INPUT lines.
        static readonly string[] Actions = { "Jump", "Fire", "Fire2", "Action", "Back", "Start", "Dash", "B8", "B9", "B10" };
        static MethodInfo rewiredButtonDown;
        static object rewiredPlayer;

        static partial void PortInput()
        {
            if (RewiredDirect.Answers(0))
            {
                // Rewired's frame is skipped (compat/RewiredDirect.cs): its actions as the game gets them.
                foreach (string action in Actions)
                    if (RewiredDirect.ButtonDown(0, action)) Debug.Log("HUNT_INPUT action " + action);
                return;
            }
            if (rewiredPlayer == null)
            {
                Type reInput = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Rewired.ReInput", false)).FirstOrDefault(t => t != null);
                if (reInput == null || !(bool)reInput.GetProperty("isReady").GetValue(null, null)) return;
                object players = reInput.GetProperty("players").GetValue(null, null);
                rewiredPlayer = players.GetType().GetMethod("GetPlayer", new[] { typeof(int) }).Invoke(players, new object[] { 0 });
                rewiredButtonDown = rewiredPlayer.GetType().GetMethod("GetButtonDown", new[] { typeof(string) });
            }
            foreach (string action in Actions)
                if ((bool)rewiredButtonDown.Invoke(rewiredPlayer, new object[] { action })) Debug.Log("HUNT_INPUT action " + action);
        }

        // -hunt-census: what is loaded, counted. Textures by their pixels (MB at 4 bytes a pixel, what the
        // game's uncompressed RGBA32 sheets take), the ones with no name (made at run time: the game's text)
        // apart; meshes by their vertices.
        static void Census(float t)
        {
            int textures = 0, unnamed = 0;
            double pixels = 0, unnamedPixels = 0;
            var byName = new Dictionary<string, int>();
            foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                textures++;
                double size = (double)texture.width * texture.height;
                pixels += size;
                if (!string.IsNullOrEmpty(texture.name))
                {
                    string key = texture.name + "(" + texture.width + "x" + texture.height + ")";
                    int seen;
                    byName.TryGetValue(key, out seen);
                    byName[key] = seen + 1;
                }
                if (string.IsNullOrEmpty(texture.name))
                {
                    unnamed++;
                    unnamedPixels += size;
                }
            }
            int meshes = 0;
            long vertices = 0;
            foreach (Mesh mesh in Resources.FindObjectsOfTypeAll<Mesh>())
            {
                meshes++;
                vertices += mesh.vertexCount;
            }
            int renderTextures = Resources.FindObjectsOfTypeAll<RenderTexture>().Length;
            int sprites = Resources.FindObjectsOfTypeAll<Sprite>().Length;
            int clips = 0, loadedClips = 0;
            foreach (AudioClip clip in Resources.FindObjectsOfTypeAll<AudioClip>())
            {
                clips++;
                if (clip.loadState == AudioDataLoadState.Loaded) loadedClips++;
            }
            int materials = Resources.FindObjectsOfTypeAll<Material>().Length;
            int objects = Resources.FindObjectsOfTypeAll<GameObject>().Length;
            int bundles = Resources.FindObjectsOfTypeAll<AssetBundle>().Length;
            Debug.Log(new StringBuilder("HUNT_CENSUS t=").Append(t.ToString("F1", Inv))
                .Append(" textures=").Append(textures).Append(" textureMB=").Append((pixels * 4 / 1048576.0).ToString("F1", Inv))
                .Append(" unnamedTextures=").Append(unnamed).Append(" unnamedMB=").Append((unnamedPixels * 4 / 1048576.0).ToString("F2", Inv))
                .Append(" renderTextures=").Append(renderTextures)
                .Append(" meshes=").Append(meshes).Append(" meshVerts=").Append(vertices)
                .Append(" sprites=").Append(sprites).Append(" clips=").Append(clips).Append('/').Append(loadedClips)
                .Append(" materials=").Append(materials).Append(" gameObjects=").Append(objects).Append(" bundles=").Append(bundles).ToString());
            // Textures loaded more than once under one name: a sheet read again while its old copy stays.
            var twice = byName.Where(p => p.Value > 1).OrderByDescending(p => p.Value).Take(12).ToArray();
            if (twice.Length > 0)
                Debug.Log("HUNT_CENSUS_DUP " + string.Join(" ", twice.Select(p => p.Key + "=" + p.Value).ToArray()));
        }
    }
}
