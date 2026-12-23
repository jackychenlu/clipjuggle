// dotnet run -c Release --project "DotNetTests~/Bench"
// Each character has 6 clips and a 3-clip locomotion blend with events. Every frame, about one character in 60
// switches state with a fade, so several states are mid-fade at any time. Prints time per character per frame
// for Mixer.Update alone, and bytes allocated per frame after warm-up.
using System;
using System.Diagnostics;
using ClipJuggle;

static class Program
{
    static void Main()
    {
        Console.WriteLine($".NET {Environment.Version}, {Environment.ProcessorCount} logical cores, {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        Console.WriteLine("| characters | ns per character per frame (median of 7) | bytes allocated per frame |");
        Console.WriteLine("|---|---|---|");
        foreach (int n in new[] { 100, 1000, 10000 }) Run(n);
    }

    static void Run(int count)
    {
        var rng = new Random(42);
        var mixers = new Mixer[count];
        var states = new AnimState[count][];
        long fired = 0;
        for (int i = 0; i < count; i++)
        {
            var m = mixers[i] = new Mixer();
            var list = new AnimState[7];
            for (int k = 0; k < 6; k++) list[k] = m.Add(new ClipState("clip" + k, 0.5 + k * 0.3, k != 3));
            var move = new Blend1D(new[] { new ClipState("idle", 2, true), new ClipState("walk", 1, true), new ClipState("run", 0.6, true) }, new[] { 0f, 1.5f, 5f });
            list[6] = m.Add(move);
            move.Events.Add(0.25, () => fired++);
            move.Events.Add(0.75, () => fired++);
            list[3].Events.OnEnd = () => fired++;
            m.Play(list[6]);
            states[i] = list;
        }
        void Frame(int f)
        {
            for (int i = 0; i < count; i++)
            {
                if (rng.Next(60) == 0) mixers[i].Play(states[i][rng.Next(7)], 0.25f);
                ((Blend1D)states[i][6]).Parameter = (f + i) % 500 / 100f;
                mixers[i].Update(1f / 60f);
            }
        }
        for (int f = 0; f < 300; f++) Frame(f);
        int frames = Math.Max(30, 200000 / count);
        var samples = new double[7];
        long bytes = 0;
        var sw = new Stopwatch();
        for (int r = 0; r < samples.Length; r++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            sw.Restart();
            for (int f = 0; f < frames; f++) Frame(f);
            sw.Stop();
            bytes += GC.GetAllocatedBytesForCurrentThread() - before;
            samples[r] = sw.Elapsed.TotalMilliseconds * 1e6 / frames / count;
        }
        Array.Sort(samples);
        Console.WriteLine($"| {count} | {samples[3]:F0} | {(double)bytes / (frames * samples.Length):F1} |");
        if (fired == 0) throw new Exception("no events fired");
    }
}
