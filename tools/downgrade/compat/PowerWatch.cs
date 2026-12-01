using System;
using System.Globalization;
using System.Threading;
using UnityEngine;

// Sleep and resume on the PS Vita (docs/vita.md, Sleep and resume). The system suspends the whole app when the
// power button is pressed and resumes it on wake. Unity sends no OnApplicationPause and no focus off before a
// sleep, only OnApplicationFocus(true) after the wake (seen in Mother Russia Bleeds' port, Unity 2018.2 too), so a
// wake is found after the fact: by that focus event, or by a jump of the wall clock. This logs what the app sees
// of it, so a log pulled after a hang says how far the resume got:
//   HUNT_POWER pause on|off, focus on|off       Unity's OnApplicationPause / OnApplicationFocus, with the wall clock
//   HUNT_POWER thread back after <s> s          a background thread (managed calls only: the wall clock and
//                                               Thread.Sleep) saw the wall clock jump: the app's threads run again
//   HUNT_POWER main thread back after <s> s     the main thread's first Update after a jump of the wall clock (also
//                                               a long loading frame: the line gives realtimeSinceStartup's step too)
// It also tells Clock's keeper when to leave the system's power service alone (Hold): while the app is paused or
// unfocused, and for Settle seconds after it is resumed, refocused, or any of these watchers (the HuntPower thread,
// the main thread, the keeper itself) sees the wall clock jump. The system restores its own clocks on resume, and a
// scePowerSet*ClockFrequency call in the middle of that is the suspect for a hang of the whole console after a
// wake in Mother Russia Bleeds' port, which has the same keeper.
//   -hunt-clock-settle <s>   the wait after a resume before the keeper sets the clocks again (default 5)
//   -hunt-power-log off      no HUNT_POWER lines (the watching and the hold stay)
// Started from Diag.Install, before Clock (a RuntimeInitializeOnLoadMethod: the build lists those). Off the PS Vita:
// nothing.
// Part of HuntCompat; see Compat2018.cs.
namespace HuntCompat
{
    public class PowerWatch : MonoBehaviour
    {
        // A jump of the wall clock this much past the thread's or frame's own wait counts as a suspend.
        const double GapSeconds = 4.0;
        const double DefaultSettle = 5.0;

        static bool started, quiet;
        static volatile bool paused, unfocused;
        static long holdUntil;  // DateTime.UtcNow ticks; Interlocked
        static double settle = DefaultSettle;
        DateTime lastFrame;
        float lastRealtime;

        // The wait after a resume, in seconds (-hunt-clock-settle).
        internal static double Settle { get { return settle; } }

        // True while the app is paused or unfocused, or within Settle seconds of coming back. A deadline more than
        // Settle ahead means the wall clock stepped back since (a time sync once Wi-Fi is back): the hold starts
        // again from now, so a step back neither ends it early nor stretches it past Settle.
        internal static bool Hold
        {
            get
            {
                if (paused || unfocused) return true;
                long until = Interlocked.Read(ref holdUntil), now = DateTime.UtcNow.Ticks, span = TimeSpan.FromSeconds(settle).Ticks;
                if (until - now > span)
                {
                    Interlocked.CompareExchange(ref holdUntil, now + span, until);
                    return true;
                }
                return now < until;
            }
        }

        // Starts (or restarts) the Settle seconds after a resume.
        internal static void Resumed()
        {
            Interlocked.Exchange(ref holdUntil, DateTime.UtcNow.AddSeconds(settle).Ticks);
        }

        // The time of day for the lines, as the console's clock shows it.
        internal static string Now()
        {
            return DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }

        static void Line(string text)
        {
            if (!quiet) Debug.Log(text);
        }

        // From Diag.Install, before Clock.Install.
        internal static void Install(string[] args)
        {
            if (!HuntFlags.Vita || started) return;
            started = true;
            float value = HuntFlags.Number(args, "-hunt-clock-settle", (float)DefaultSettle);
            settle = value >= 0f ? value : DefaultSettle;
            quiet = HuntFlags.Value(args, "-hunt-power-log") == "off";
            var host = new GameObject("HuntPowerWatch");
            DontDestroyOnLoad(host);
            host.AddComponent<PowerWatch>();
            new Thread(Watch) { IsBackground = true, Name = "HuntPower" }.Start();
            Debug.Log("HUNT_POWER watching at " + Now() + ": the clock keeper waits " + settle.ToString("F1", CultureInfo.InvariantCulture) +
                      " s after a resume");
        }

        static void Watch()
        {
            DateTime last = DateTime.UtcNow;
            while (true)
            {
                Thread.Sleep(1000);
                DateTime now = DateTime.UtcNow;
                double gap = (now - last).TotalSeconds - 1.0;
                last = now;
                if (gap < GapSeconds) continue;
                Resumed();
                Line("HUNT_POWER thread back after " + gap.ToString("F1", CultureInfo.InvariantCulture) + " s at " + Now());
            }
        }

        void Start()
        {
            lastFrame = DateTime.UtcNow;
            lastRealtime = Time.realtimeSinceStartup;
        }

        void Update()
        {
            DateTime now = DateTime.UtcNow;
            double gap = (now - lastFrame).TotalSeconds;
            float realtime = Time.realtimeSinceStartup, step = realtime - lastRealtime;
            lastFrame = now;
            lastRealtime = realtime;
            if (gap < GapSeconds) return;
            if (gap > step + GapSeconds) Resumed();  // not a long loading frame: the wall clock ran on without the app
            Line("HUNT_POWER main thread back after " + gap.ToString("F1", CultureInfo.InvariantCulture) + " s at " + Now() + " (frame " +
                 Time.frameCount + ", realtimeSinceStartup +" + step.ToString("F1", CultureInfo.InvariantCulture) + " s)");
        }

        void OnApplicationPause(bool pause)
        {
            paused = pause;
            if (!pause) Resumed();
            Line("HUNT_POWER pause " + (pause ? "on" : "off") + " at " + Now() + " (t=" +
                 Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) + ")");
        }

        void OnApplicationFocus(bool focus)
        {
            unfocused = !focus;
            if (focus) Resumed();
            Line("HUNT_POWER focus " + (focus ? "on" : "off") + " at " + Now() + " (t=" +
                 Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) + ")");
        }
    }
}
