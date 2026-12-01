using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

// Sleep and resume on the PS Vita (docs/vita.md, Sleep and resume). The system suspends the whole app when the
// power button is pressed and resumes it on wake. Unity sends no OnApplicationPause and no focus off before a
// sleep, only OnApplicationFocus(true) after the wake (seen in Mother Russia Bleeds' port, Unity 2018.2 too), so a
// wake is found after the fact: by that focus event, or by a jump of the wall clock. This logs what the app sees
// of it, so a log pulled after a hang says how far the resume got (times of day are UTC):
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
// The wall clock is the console's real-time clock, sceRtcGetCurrentTick (Wall). The PS Vita's IL2CPP has no
// DateTime.UtcNow (GetSystemTimeAsFileTime is unimplemented: Saves.cs), and its Stopwatch and Unity's
// realtimeSinceStartup are the process's time, which stands still while the console sleeps. libil2cpp itself calls
// sceRtcGetCurrentTick (os/PSP2/Time.cpp), so the module already links it, and an "__Internal" DllImport reaches it
// as Gc.cs reaches the collector's functions. Mother Russia Bleeds' port, on Unity 5.3, reads DateTime.UtcNow.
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
        const double DefaultSettle = 5.0, MaxSettle = 3600.0;

        static bool started, quiet;
        static volatile bool paused, unfocused;
        static long holdUntil;  // Wall ticks; Interlocked
        static int epoch;  // counts the holds started (Resumed, pause on, focus off); Interlocked
        static int resuming;  // Resumed calls under way: Hold is on until their deadline is stored; Interlocked
        static double settle = DefaultSettle;
        static volatile bool noRtc;
        // Wall's fallback: the process's time since the class loaded, from the real-time clock's reading at Install.
        static readonly System.Diagnostics.Stopwatch since = System.Diagnostics.Stopwatch.StartNew();
        static long fallbackBase;
        long lastFrame;
        float lastRealtime;

        // The console's real-time clock: microseconds since 1 January 0001, UTC.
        [DllImport("__Internal")] static extern int sceRtcGetCurrentTick(out ulong tick);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static long Rtc()
        {
            ulong tick;
            return sceRtcGetCurrentTick(out tick) < 0 ? -1 : (long)tick * 10;
        }

        // The wall clock in DateTime ticks (UTC), which runs on while the console sleeps: the real-time clock on the
        // PS Vita. If that fails (logged once), the process's time from then on: it stands still in a sleep, so only
        // Unity's focus and pause events see one, but it runs, so a hold still ends. (This player's DateTime.UtcNow
        // stands still: a hold measured on it would never end.)
        internal static long Wall()
        {
            if (!noRtc)
            {
                string failure;
                try
                {
                    long ticks = Rtc();
                    if (ticks >= 0) return ticks;
                    failure = "an error";
                }
                catch (Exception e)
                {
                    failure = e.GetType().Name + ": " + e.Message;
                }
                noRtc = true;
                Debug.Log("HUNT_POWER no real-time clock (" + failure + "), the process's time instead: only focus and pause events see a sleep");
            }
            return fallbackBase + since.Elapsed.Ticks;
        }

        // The seconds between two Wall readings.
        internal static double Seconds(long from, long to)
        {
            return (to - from) / (double)TimeSpan.TicksPerSecond;
        }

        // The wait after a resume, in seconds (-hunt-clock-settle).
        internal static double Settle { get { return settle; } }

        // Goes up each time a hold starts. The keeper notes it as a check starts and makes no set once it has
        // moved (Clock.Blocked), however short the hold was and whenever in the check it began.
        internal static int Epoch { get { return Thread.VolatileRead(ref epoch); } }

        // True while the app is paused or unfocused, or within Settle seconds of coming back. A deadline more than
        // Settle (and a second, for a deadline stored after the clock was read here) ahead means the wall clock
        // stepped back since (a time sync once Wi-Fi is back): the hold starts again from now, so a step back
        // neither ends it early nor stretches it past Settle by more than that second.
        internal static bool Hold
        {
            get
            {
                long now = Wall();  // first, so the flags and deadline read after it are the latest
                if (paused || unfocused || Thread.VolatileRead(ref resuming) > 0) return true;
                long until = Interlocked.Read(ref holdUntil), span = TimeSpan.FromSeconds(settle).Ticks;
                if (until - now > span + TimeSpan.TicksPerSecond)
                {
                    // Read the clock again before taking it for a step back: the first reading may be old (this
                    // thread descheduled), and the deadline stored since. The hold is on either way.
                    now = Wall();
                    if (until - now > span + TimeSpan.TicksPerSecond) Interlocked.CompareExchange(ref holdUntil, now + span, until);
                    return true;
                }
                return now < until;
            }
        }

        // Starts (or restarts) the Settle seconds after a resume. Called from the HuntPower, main and keeper threads at
        // once at a wake: the clock is read again whenever another call stored first, so an earlier reading never
        // replaces a later deadline (and a deadline is still always now + Settle, for Hold's step-back test).
        // The epoch goes up before the deadline is stored and again after, so a check that started on either side
        // of the store sees it move, however short the hold.
        // While one is under way (the thread descheduled before it stores), Hold is on.
        internal static void Resumed()
        {
            Interlocked.Increment(ref resuming);
            try
            {
                Interlocked.Increment(ref epoch);
                long span = TimeSpan.FromSeconds(settle).Ticks, seen, until;
                do
                {
                    seen = Interlocked.Read(ref holdUntil);
                    until = Wall() + span;
                }
                while (Interlocked.CompareExchange(ref holdUntil, until, seen) != seen);
                Interlocked.Increment(ref epoch);
            }
            finally
            {
                Interlocked.Decrement(ref resuming);
            }
        }

        // The time of day for the lines, UTC (the console's time zone is out of reach, as in Saves.cs).
        internal static string Now()
        {
            return new DateTime(Wall(), DateTimeKind.Utc).ToString("HH:mm:ss", CultureInfo.InvariantCulture);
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
            settle = value >= 0f && value <= MaxSettle ? value : DefaultSettle;  // NaN and out of range: the default
            fallbackBase = Wall() - since.Elapsed.Ticks;  // before any thread reads it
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
            long last = Wall();
            while (true)
            {
                Thread.Sleep(1000);
                long now = Wall();
                double gap = Seconds(last, now) - 1.0;
                last = now;
                if (Math.Abs(gap) < GapSeconds) continue;  // a step back as well (a time sync at a wake)
                Resumed();
                Line("HUNT_POWER thread back after " + gap.ToString("F1", CultureInfo.InvariantCulture) + " s at " + Now() +
                     (gap < 0 ? " (the wall clock stepped back)" : ""));
            }
        }

        void Start()
        {
            lastFrame = Wall();
            lastRealtime = Time.realtimeSinceStartup;
        }

        void Update()
        {
            long now = Wall();
            double gap = Seconds(lastFrame, now);
            float realtime = Time.realtimeSinceStartup, step = realtime - lastRealtime;
            lastFrame = now;
            lastRealtime = realtime;
            if (Math.Abs(gap) < GapSeconds) return;
            // Not a long loading frame: the wall clock ran on without the app, or stepped back (a time sync at a wake).
            if (gap < 0 || gap > step + GapSeconds) Resumed();
            Line("HUNT_POWER main thread back after " + gap.ToString("F1", CultureInfo.InvariantCulture) + " s at " + Now() + " (frame " +
                 Time.frameCount + ", realtimeSinceStartup +" + step.ToString("F1", CultureInfo.InvariantCulture) + " s)");
        }

        // The deadline goes in before the flag clears, so Hold has no moment between the two.
        void OnApplicationPause(bool pause)
        {
            if (!pause) Resumed();
            paused = pause;
            if (pause) Interlocked.Increment(ref epoch);
            Line("HUNT_POWER pause " + (pause ? "on" : "off") + " at " + Now() + " (t=" +
                 Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) + ")");
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus) Resumed();
            unfocused = !focus;
            if (!focus) Interlocked.Increment(ref epoch);
            Line("HUNT_POWER focus " + (focus ? "on" : "off") + " at " + Now() + " (t=" +
                 Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) + ")");
        }
    }
}
