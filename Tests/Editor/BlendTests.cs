using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ClipJuggle.Tests
{
    public class BlendTests
    {
        static ClipState Clip(string name, double length = 1.0, bool loop = true) => new ClipState(name, length, loop);

        static Blend1D Locomotion(out ClipState idle, out ClipState walk, out ClipState run)
        {
            idle = Clip("idle", 2.0);
            walk = Clip("walk", 1.0);
            run = Clip("run", 0.5);
            return new Blend1D(new[] { idle, walk, run }, new[] { 0f, 1.5f, 5f });
        }

        [Test]
        public void Blend1DSharesWeightBetweenNeighbours()
        {
            var b = Locomotion(out var idle, out var walk, out var run);
            b.Parameter = -3f; b.RefreshWeights();
            Assert.AreEqual(1f, idle.Weight);
            b.Parameter = 0.75f; b.RefreshWeights();
            Assert.AreEqual(0.5f, idle.Weight, 1e-6f);
            Assert.AreEqual(0.5f, walk.Weight, 1e-6f);
            Assert.AreEqual(0f, run.Weight);
            b.Parameter = 4.3f; b.RefreshWeights();
            Assert.AreEqual(0.2f, walk.Weight, 1e-5f);
            Assert.AreEqual(0.8f, run.Weight, 1e-5f);
            b.Parameter = 99f; b.RefreshWeights();
            Assert.AreEqual(1f, run.Weight);
        }

        [Test]
        public void Blend1DNeedsRisingThresholds()
        {
            Assert.Throws<ArgumentException>(() => new Blend1D(new[] { Clip("a"), Clip("b") }, new[] { 1f, 1f }));
            Assert.Throws<ArgumentException>(() => new Blend1D(new[] { Clip("a"), Clip("b") }, new[] { 1f }));
            Assert.Throws<ArgumentException>(() => new Blend1D(new ClipState[0], new float[0]));
            var shared = Clip("x");
            Assert.Throws<ArgumentException>(() => new Blend1D(new[] { shared, shared }, new[] { 0f, 1f }));
        }

        [Test]
        public void SynchronizedClipsFinishTheirCyclesTogether()
        {
            var m = new Mixer();
            var b = m.Add(Locomotion(out var idle, out var walk, out var run));
            b.Parameter = 3.25f; // halfway between walk (1 s) and run (0.5 s)
            m.Play(b);
            m.Update(0f);
            Assert.AreEqual(0.75, b.Length, 1e-6);
            m.Update(0.375f);
            Assert.AreEqual(0.5, b.NormalizedTime, 1e-6);
            Assert.AreEqual(0.5, walk.Time / walk.Length, 1e-6);
            Assert.AreEqual(0.5, run.Time / run.Length, 1e-6);
            Assert.AreEqual(0.5, idle.Time / idle.Length, 1e-6, "clips with no weight keep in step too");
            Assert.AreEqual(1.0 / 0.75, walk.FrameSpeed, 1e-6);
            Assert.AreEqual(0.5 / 0.75, run.FrameSpeed, 1e-6);
        }

        [Test]
        public void UnsynchronizedClipsRunAtTheBlendSpeed()
        {
            var m = new Mixer();
            var b = m.Add(Locomotion(out var idle, out var walk, out var run));
            b.Synchronize = false;
            b.Speed = 2f;
            m.Play(b);
            m.Update(0.25f);
            Assert.AreEqual(0.5, walk.Time, 1e-6);
            Assert.AreEqual(0.5, run.Time, 1e-6);
            Assert.AreEqual(2f, run.FrameSpeed);
        }

        [Test]
        public void BlendEventsUseTheMixedCycle()
        {
            var m = new Mixer();
            var b = m.Add(Locomotion(out _, out _, out _));
            b.Parameter = 1.5f; // walk alone: 1 s cycle
            int steps = 0;
            b.Events.Add(0.5, () => steps++);
            m.Play(b);
            m.Update(0f);
            for (int i = 0; i < 30; i++) m.Update(0.1f); // 3 s
            Assert.AreEqual(3, steps);
            Assert.IsTrue(b.IsLooping);
        }

        [Test]
        public void SettingBlendTimeMovesEveryClip()
        {
            var m = new Mixer();
            var b = m.Add(Locomotion(out var idle, out var walk, out var run));
            m.Play(b);
            b.NormalizedTime = 0.25;
            Assert.AreEqual(0.5, idle.Time, 1e-9);
            Assert.AreEqual(0.25, walk.Time, 1e-9);
            Assert.IsTrue(run.TimeJumped);
        }

        [Test]
        public void ChildClipsCanNotBePlayedAlone()
        {
            var b = Locomotion(out var idle, out _, out _);
            var m = new Mixer();
            m.Add(b);
            Assert.Throws<ArgumentException>(() => m.Add(idle));
            Assert.AreSame(b, idle.Parent);
        }

        [Test]
        public void Blend2DGivesAPointToItsClip()
        {
            var b = Strafe(out var clips);
            b.ParameterX = 1f; b.ParameterY = 0f; b.RefreshWeights();
            Assert.AreEqual(1f, clips[2].Weight, 1e-6f);
            Assert.AreEqual(0f, clips[0].Weight, 1e-6f);
        }

        [Test]
        public void Blend2DMixesBetweenPoints()
        {
            var b = Strafe(out var clips);
            b.ParameterX = 0f; b.ParameterY = 0.5f; b.RefreshWeights();
            Assert.AreEqual(0.5f, clips[0].Weight, 1e-5f, "idle");
            Assert.AreEqual(0.5f, clips[1].Weight, 1e-5f, "forward");
            // Symmetric parameters give symmetric weights.
            b.ParameterX = 0.5f; b.ParameterY = 0.5f; b.RefreshWeights();
            float right = clips[2].Weight;
            b.ParameterX = -0.5f; b.RefreshWeights();
            Assert.AreEqual(right, clips[3].Weight, 1e-5f);
        }

        [Test]
        public void Blend2DWeightsAreNeverNegativeAndAddUpToOne()
        {
            var b = Strafe(out var clips);
            var rng = new Random(7);
            for (int i = 0; i < 2000; i++)
            {
                b.ParameterX = (float)(rng.NextDouble() * 6 - 3);
                b.ParameterY = (float)(rng.NextDouble() * 6 - 3);
                b.RefreshWeights();
                float sum = 0f;
                foreach (var c in clips)
                {
                    Assert.GreaterOrEqual(c.Weight, 0f);
                    sum += c.Weight;
                }
                Assert.AreEqual(1f, sum, 1e-4f);
            }
        }

        [Test]
        public void Blend2DRefusesTwoClipsAtOnePoint()
        {
            Assert.Throws<ArgumentException>(() => new Blend2D(new[] { Clip("a"), Clip("b") }, new[] { 0f, 0f }, new[] { 1f, 1f }));
        }

        static Blend2D Strafe(out ClipState[] clips)
        {
            clips = new[] { Clip("idle"), Clip("forward"), Clip("right"), Clip("left"), Clip("back") };
            return new Blend2D(clips, new[] { 0f, 0f, 1f, -1f, 0f }, new[] { 0f, 1f, 0f, 0f, -1f });
        }
    }
}
