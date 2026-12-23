# Benchmark

`dotnet run -c Release --project "DotNetTests~/Bench"`, run on 2026-12-23.

This times `Mixer.Update` only, in .NET 8. It does **not** include Unity's own graph evaluation or the component's
calls into Unity, and Unity runs C# on Mono or IL2CPP, not on .NET 8. Treat it as a sign that the core is cheap, not
as a Unity number. The Performance sample in `Samples~` measures the whole thing inside Unity, but it has never been run.

Setup: each character has 6 clips (one of them not looping, with an end event) and a 3-clip locomotion blend with
two events. Every frame the blend parameter changes, and about one character in 60 switches state with a 0.25 second
fade. 300 frames of warm-up, then 7 timed rounds; the table shows the median round.

Machine: cloud Linux container, Intel Xeon at 2.30 GHz, 4 logical cores, Ubuntu 24.04, .NET 8.0.34. One thread.

| characters | nanoseconds per character per frame | bytes allocated per frame |
|---|---|---|
| 100 | 130 | 0.0 |
| 1000 | 202 | 0.0 |
| 10000 | 232 | 0.0 |

The adapter test `SteadyFramesDoNotAllocate` also checks that 2000 frames of the component, against the stand-in,
allocate nothing.
