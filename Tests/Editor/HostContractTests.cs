using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ClipJuggle.Tests
{
    /// <summary>
    /// The promise the core makes to a host such as the Unity component: if, after each update, the host sets a
    /// clip's time to SyncTime when TimeJumped is true and then advances it by deltaTime times FrameSpeed, the clip's
    /// time equals the core's time. This plays thousands of random frames, with callbacks that switch and jump.
    /// </summary>
    public class HostContractTests
    {
        [Test]
        public void MirroredClipTimesMatchTheCore([Values(1, 2, 3, 4, 5)] int seed)
        {
            var rng = new Random(seed);
            var m = new Mixer();
            var states = new List<AnimState>
            {
                m.Add(new ClipState("idle", 2.0, true)),
                m.Add(new ClipState("attack", 0.8, false)),
                m.Add(new ClipState("hit", 0.3, false)),
                m.Add(new Blend1D(new[] { new ClipState("walk", 1.0, true), new ClipState("run", 0.6, true) }, new[] { 0f, 1f })),
                m.Add(new Blend2D(new[] { new ClipState("c", 1.2, true), new ClipState("f", 0.9, true), new ClipState("r", 0.7, true) }, new[] { 0f, 0f, 1f }, new[] { 0f, 1f, 0f })),
            };
            // Callbacks that change things in the middle of a frame.
            states[1].Events.OnEnd = () => m.Play(states[rng.Next(states.Count)], (float)rng.NextDouble() * 0.3f);
            states[2].Events.Add(0.5, () => m.PlayFromStart(states[1], 0.1f));
            states[0].Events.Add(0.25, () => { if (rng.Next(3) == 0) states[3].NormalizedTime = rng.NextDouble(); });
            states[3].Events.OnEnd = () => { if (rng.Next(2) == 0) m.PlayFromStart(states[2]); };

            var mirror = new Dictionary<ClipState, double>();
            m.Play(states[0]);
            for (int frame = 0; frame < 3000; frame++)
            {
                switch (rng.Next(12))
                {
                    case 0: m.Play(states[rng.Next(states.Count)], (float)rng.NextDouble() * 0.5f); break;
                    case 1: m.PlayFromStart(states[rng.Next(states.Count)], rng.Next(2) * 0.2f); break;
                    case 2: states[rng.Next(states.Count)].Speed = (float)(rng.NextDouble() * 3 - 1); break;
                    case 3: states[rng.Next(states.Count)].Time = rng.NextDouble(); break;
                    case 4: ((Blend1D)states[3]).Parameter = (float)rng.NextDouble(); break;
                    case 5: ((Blend2D)states[4]).ParameterX = (float)rng.NextDouble(); break;
                    case 6: if (rng.Next(20) == 0) m.Stop(0.2f); break;
                }
                float dt = rng.Next(10) == 0 ? 0f : (float)(rng.NextDouble() * 0.05);
                m.Update(dt);
                foreach (var s in m.States)
                {
                    foreach (var leaf in Leaves(s))
                    {
                        mirror.TryGetValue(leaf, out double t);
                        if (leaf.TimeJumped) t = leaf.SyncTime;
                        t += (double)dt * leaf.FrameSpeed;
                        mirror[leaf] = t;
                        Assert.AreEqual(leaf.Time, t, 1e-9, "frame " + frame + ", clip " + leaf.Clip);
                    }
                    Assert.That(s.Weight, Is.InRange(0f, 1f));
                }
                m.AfterSync();
            }
        }

        static IEnumerable<ClipState> Leaves(AnimState s)
        {
            if (s is ClipState c) yield return c;
            else foreach (var child in ((BlendState)s).Children) yield return child;
        }
    }
}
