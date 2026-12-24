// Runs ClipJuggler.cs against the stand-in in UnityStandIn.cs. This shows that the component drives the playables
// the way the core says: the right clips, at the right times and weights, under the stand-in's simple model of a
// graph. It cannot show how Unity itself samples, mixes or applies root motion.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ClipJuggle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;

namespace ClipJuggle.AdapterTests
{
    public class AdapterTests
    {
        static AnimationClip Clip(string name, float length, bool loop = true) => new AnimationClip { name = name, lengthValue = length, loopingValue = loop };

        static ClipJuggler Spawn()
        {
            var siblings = new List<Component>();
            var animator = new Animator { siblings = siblings };
            var juggler = new ClipJuggler { siblings = siblings, name = "Hero" };
            siblings.Add(animator);
            siblings.Add(juggler);
            Call(juggler, "Awake");
            Call(juggler, "OnEnable");
            return juggler;
        }

        static void Call(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);

        static IEnumerable<ClipState> Leaves(AnimState s) => s is ClipState c ? new[] { c } : ((BlendState)s).Children;

        // What the core says should be playing, against what the stand-in graph actually evaluated.
        static void AssertGraphMatchesCore(ClipJuggler j, string where, bool evaluate = false)
        {
            if (evaluate) j.Step(0f);
            var expected = new List<string>();
            void Add(Mixer mixer, double layerWeight)
            {
                foreach (var s in mixer.States)
                    foreach (var c in Leaves(s))
                        expected.Add($"{((AnimationClip)c.Clip).name} t={c.Time:F6} w={layerWeight * s.Weight * (s is BlendState ? c.Weight : 1f):F5}");
            }
            Add(j.Mixer, 1);
            foreach (var layer in j.Layers) Add(layer.Mixer, layer.Weight);
            var actual = j.Graph.sim.leaves.Select(l => $"{l.node.clip.name} t={l.node.time:F6} w={l.weight:F5}").ToList();
            expected.Sort(StringComparer.Ordinal);
            actual.Sort(StringComparer.Ordinal);
            CollectionAssert.AreEqual(expected, actual, where);
        }

        [Test]
        public void BuildsAManualGraphOnTheAnimator()
        {
            var j = Spawn();
            var sim = j.Graph.sim;
            Assert.AreEqual(DirectorUpdateMode.Manual, sim.mode);
            Assert.IsTrue(sim.playing);
            Assert.IsNotNull(sim.outputSource);
            Assert.AreSame(j.Animator, j.GetComponent<Animator>());
            j.Play(Clip("idle", 1f));
            j.Step(0.1f);
            AssertGraphMatchesCore(j, "after one frame");
            Assert.AreEqual(1, sim.evaluations);
        }

        [Test]
        public void FollowsTheCoreThroughRandomPlay([Values(11, 12, 13)] int seed)
        {
            var rng = new System.Random(seed);
            var j = Spawn();
            var idle = Clip("idle", 2f);
            var attack = Clip("attack", 0.8f, loop: false);
            var hit = Clip("hit", 0.3f, loop: false);
            var walk = Clip("walk", 1f);
            var run = Clip("run", 0.6f);
            var blend = j.CreateBlend1D((idle, 0f), (walk, 1.5f), (run, 5f));
            var strafe = j.CreateBlend2D((Clip("fwd", 0.9f), new Vector2(0, 1)), (Clip("left", 0.7f), new Vector2(-1, 0)), (Clip("right", 0.7f), new Vector2(1, 0)));
            var all = new List<AnimState> { j.GetState(idle), j.GetState(attack), j.GetState(hit), blend, strafe };
            j.GetState(attack).Events.OnEnd = () => j.Play(blend, 0.2f);
            j.GetState(hit).Events.Add(0.5, () => j.PlayFromStart(attack, 0.1f));
            blend.Events.Add(0.3, () => { if (rng.Next(4) == 0) j.PlayFromStart(hit); });
            j.Play(idle);
            for (int frame = 0; frame < 2000; frame++)
            {
                switch (rng.Next(10))
                {
                    case 0: j.Play(all[rng.Next(all.Count)], (float)rng.NextDouble() * 0.4f); break;
                    case 1: j.PlayFromStart(all[rng.Next(all.Count)], rng.Next(2) * 0.15f); break;
                    case 2: blend.Parameter = (float)(rng.NextDouble() * 6); break;
                    case 3: strafe.ParameterX = (float)(rng.NextDouble() * 2 - 1); break;
                    case 4: all[rng.Next(all.Count)].Speed = (float)(rng.NextDouble() * 2.5 - 0.5); break;
                }
                j.Step(rng.Next(15) == 0 ? 0f : (float)(rng.NextDouble() * 0.04));
                AssertGraphMatchesCore(j, "frame " + frame);
            }
        }

        [Test]
        public void LayersFollowTheCoreThroughRandomPlay([Values(21, 22)] int seed)
        {
            var rng = new System.Random(seed);
            var j = Spawn();
            var walk = Clip("walk", 1f);
            var reload = Clip("reload", 0.7f, loop: false);
            var wave = Clip("wave", 0.9f);
            var breathe = Clip("breathe", 3f);
            j.Play(walk);
            j.Step(0.1f);
            var upper = j.AddLayer(new AvatarMask());
            AssertGraphMatchesCore(j, "before the layer's first frame", evaluate: true);
            JuggleLayer extra = null;
            var aim = upper.CreateBlend1D((wave, 0f), (breathe, 1f));
            upper.GetState(reload).Events.OnEnd = () => upper.Stop(0.2f);
            for (int frame = 0; frame < 1500; frame++)
            {
                if (frame == 700)
                {
                    extra = j.AddLayer(additive: true);
                    extra.FullWeight = 0.5f;
                }
                switch (rng.Next(12))
                {
                    case 0: j.Play(rng.Next(2) == 0 ? walk : reload, (float)rng.NextDouble() * 0.3f); break;
                    case 1: upper.PlayFromStart(reload, rng.Next(2) * 0.15f); break;
                    case 2: upper.Play(wave, (float)rng.NextDouble() * 0.3f); break;
                    case 3: upper.Play(aim, 0.1f); break;
                    case 4: aim.Parameter = (float)rng.NextDouble(); break;
                    case 5: upper.Stop(rng.Next(2) * 0.2f); break;
                    case 6: extra?.Play(breathe, 0.2f); break;
                    case 7: extra?.Stop(0.3f); break;
                }
                j.Step((float)(rng.NextDouble() * 0.04));
                AssertGraphMatchesCore(j, "frame " + frame);
            }
        }

        [Test]
        public void ALayerGetsItsMaskAndItsKind()
        {
            var j = Spawn();
            j.Play(Clip("walk", 1f));
            var baseOnly = j.Graph.sim.outputSource;
            var mask = new AvatarMask();
            var upper = j.AddLayer(mask);
            var top = j.Graph.sim.outputSource;
            Assert.AreNotSame(baseOnly, top);
            Assert.AreSame(baseOnly, top.inputs[0], "the base mixer is moved, not rebuilt");
            var breathing = j.AddLayer(additive: true);
            Assert.AreEqual(3, top.inputs.Count);
            Assert.AreSame(mask, top.masks[1]);
            Assert.IsFalse(top.masks.ContainsKey(2), "no mask: Unity throws for null, so none is sent");
            CollectionAssert.AreEquivalent(new[] { 2u }, top.additive);
            CollectionAssert.AreEqual(new[] { upper, breathing }, j.Layers);
            Assert.AreSame(mask, upper.Mask);
            Assert.IsTrue(breathing.IsAdditive);
        }

        [Test]
        public void TheSameClipPlaysOnTwoLayers()
        {
            var j = Spawn();
            var wave = Clip("wave", 2f);
            var below = j.Play(wave);
            var upper = j.AddLayer();
            j.Step(0.5f);
            var above = upper.Play(wave);
            Assert.AreNotSame(below, above);
            Assert.Throws<ArgumentException>(() => j.Play(above), "a state stays on its layer");
            j.Step(0.5f);
            Assert.AreEqual(1.0, below.Time, 1e-6);
            Assert.AreEqual(0.5, above.Time, 1e-6);
            upper.Remove(above);
            j.Step(0.1f);
            AssertGraphMatchesCore(j, "after removing from the layer");
            Assert.AreSame(below, j.GetState(wave));
        }

        [Test]
        public void ACallbackMayAddALayer()
        {
            var j = Spawn();
            var a = j.Play(Clip("a", 1f));
            JuggleLayer added = null;
            a.Events.Add(0.5, () => { added = j.AddLayer(); added.Play(Clip("b", 1f)); });
            j.Step(0.6f);
            Assert.AreEqual(0.0, added.Mixer.States[0].Time, "it starts next frame");
            AssertGraphMatchesCore(j, "the frame it was added");
            j.Step(0.1f);
            AssertGraphMatchesCore(j, "the frame after");
        }

        [Test]
        public void SteadyFramesWithLayersDoNotAllocate()
        {
            var j = Spawn();
            j.Play(Clip("walk", 1f));
            var upper = j.AddLayer(new AvatarMask());
            var reload = upper.GetState(Clip("reload", 0.5f, loop: false));
            reload.Events.OnEnd = () => upper.Stop(0.2f);
            for (int i = 0; i < 350; i++) Frame(i);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2000; i++) Frame(i);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated);

            void Frame(int i)
            {
                if (i % 70 == 0) upper.PlayFromStart(reload, 0.1f);
                j.Step(0.016f);
            }
        }

        [Test]
        public void RemovingAStateCompactsTheGraph()
        {
            var j = Spawn();
            var a = Clip("a", 1f);
            var b = Clip("b", 1f);
            var c = Clip("c", 1f);
            j.Play(a);
            j.Play(b, 0.5f);
            j.GetState(c);
            j.Step(0.1f);
            var removed = j.GetState(a);
            j.Remove(removed);
            j.Step(0.1f);
            AssertGraphMatchesCore(j, "after removal");
            Assert.AreEqual(2, j.Mixer.States.Count);
            Assert.AreNotSame(removed, j.GetState(a), "asking again makes a fresh state");
            j.Play(a, 0.2f);
            for (int i = 0; i < 10; i++) j.Step(0.05f);
            AssertGraphMatchesCore(j, "after playing again");
            int live = j.Graph.sim.nodes.Count(n => !n.destroyed);
            Assert.AreEqual(1 + 3, live, "the root mixer and three clips; the removed clip's playable is gone");
        }

        [Test]
        public void RemovingABlendDestroysItsWholeSubgraph()
        {
            var j = Spawn();
            var blend = j.CreateBlend1D((Clip("w", 1f), 0f), (Clip("r", 1f), 1f));
            j.Play(blend);
            j.Step(0.1f);
            j.Remove(blend);
            j.Step(0.1f);
            Assert.AreEqual(1, j.Graph.sim.nodes.Count(n => !n.destroyed));
        }

        [Test]
        public void TimeJumpsSetTheTimeTwice()
        {
            var j = Spawn();
            var a = Clip("a", 1f);
            j.Play(a);
            j.Step(0.5f);
            var node = j.Graph.sim.leaves.Single().node;
            int before = node.setTimeCalls;
            j.GetState(a).NormalizedTime = 0.1;
            j.Step(0.1f);
            Assert.AreEqual(before + 2, node.setTimeCalls);
            Assert.AreEqual(0.2, node.time, 1e-6);
            Assert.AreEqual(0.1, node.previousTime, 1e-6, "in the stand-in, the second SetTime made the previous time the jump point");
        }

        [Test]
        public void SteadyFramesMakeNoGraphCalls()
        {
            var j = Spawn();
            j.Play(Clip("a", 1f));
            j.GetState(Clip("b", 1f));
            j.Step(0.1f);
            j.Step(0.1f);
            var sim = j.Graph.sim;
            int calls() => sim.nodes.Sum(n => n.setSpeedCalls + n.setTimeCalls + n.setWeightCalls);
            int start = calls();
            for (int i = 0; i < 100; i++) j.Step(0.016f);
            Assert.AreEqual(start, calls(), "weights and speeds that didn't change aren't sent again");
        }

        [Test]
        public void CallbackErrorsStillEvaluateTheFrame()
        {
            var j = Spawn();
            var a = j.Play(Clip("a", 1f));
            a.Events.Add(0.2, () => throw new InvalidOperationException("boom"));
            Assert.Throws<InvalidOperationException>(() => j.Step(0.5f));
            Assert.AreEqual(1, j.Graph.sim.evaluations);
            AssertGraphMatchesCore(j, "after the error");
        }

        [Test]
        public void LateUpdateUsesTheChosenClock()
        {
            var j = Spawn();
            var a = j.Play(Clip("a", 10f));
            Time.delta = 0.1f;
            Time.unscaledDelta = 0.3f;
            Call(j, "LateUpdate");
            Assert.AreEqual(0.1, a.Time, 1e-6);
            j.UnscaledTime = true;
            Call(j, "LateUpdate");
            Assert.AreEqual(0.4, a.Time, 1e-6);
            j.ManualUpdate = true;
            Call(j, "LateUpdate");
            Assert.AreEqual(0.4, a.Time, 1e-6);
        }

        [Test]
        public void DisableStopsAndDestroyFreesTheGraph()
        {
            var j = Spawn();
            j.Play(Clip("a", 1f));
            var sim = j.Graph.sim;
            Call(j, "OnDisable");
            Assert.IsFalse(sim.playing);
            Call(j, "OnDestroy");
            Assert.IsFalse(j.Graph.IsValid());
        }

        [Test]
        public void OneStatePerClip()
        {
            var j = Spawn();
            var a = Clip("a", 1f);
            Assert.AreSame(j.GetState(a), j.Play(a));
            Assert.Throws<ArgumentNullException>(() => j.Play((AnimationClip)null));
        }

        [Test]
        public void SteadyFramesDoNotAllocate()
        {
            var j = Spawn();
            var walk = Clip("walk", 1f);
            var run = Clip("run", 0.6f);
            var blend = j.CreateBlend1D((walk, 0f), (run, 1f));
            var attack = j.GetState(Clip("attack", 0.5f, loop: false));
            int steps = 0;
            blend.Events.Add(0.5, () => steps++);
            attack.Events.OnEnd = () => j.Play(blend, 0.2f);
            j.Play(blend);
            for (int i = 0; i < 200; i++) Frame(i);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2000; i++) Frame(i);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated, "bytes allocated in 2000 frames");
            Assert.Greater(steps, 0);

            void Frame(int i)
            {
                blend.Parameter = (i % 100) / 100f;
                if (i % 150 == 0) j.PlayFromStart(attack, 0.1f);
                j.Step(0.016f);
            }
        }
    }
}
