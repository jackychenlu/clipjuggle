// Core tests. They use only NUnit 3 and the core, so the same files run under Unity's Test Framework
// (as EditMode tests) and under plain .NET (DotNetTests~/CoreTests). Only the .NET run has been done.
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ClipJuggle.Tests
{
    public class PlayTests
    {
        const double Eps = 1e-5;
        static ClipState Clip(string name, double length = 1.0, bool loop = true) => new ClipState(name, length, loop);

        [Test]
        public void PlayWithoutFadeSwitchesAtOnce()
        {
            var m = new Mixer();
            var idle = m.Add(Clip("idle"));
            var walk = m.Add(Clip("walk"));
            m.Play(idle);
            m.Update(0.1f);
            m.Play(walk);
            Assert.AreEqual(0f, idle.Weight);
            Assert.AreEqual(1f, walk.Weight);
            Assert.IsFalse(idle.IsPlaying);
            Assert.AreEqual(0.0, idle.Time, Eps, "a hidden state rewinds");
            m.Update(0.25f);
            Assert.AreEqual(0.25, walk.Time, Eps);
            Assert.AreSame(walk, m.Current);
        }

        [Test]
        public void SpeedScalesTime()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 2.0));
            a.Speed = 1.5f;
            m.Play(a);
            m.Update(0.2f);
            Assert.AreEqual(0.3, a.Time, Eps);
            Assert.AreEqual(0.15, a.NormalizedTime, Eps);
        }

        [Test]
        public void FadeKeepsWeightsAddingUpAndEndsTogether()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            var b = m.Add(Clip("b"));
            var c = m.Add(Clip("c"));
            m.Play(a);
            m.Play(b, 0.5f);
            m.Update(0.2f);
            Assert.AreEqual(0.6f, a.Weight, 1e-5f);
            Assert.AreEqual(0.4f, b.Weight, 1e-5f);
            // Interrupt with a third state: all three finish at the same moment.
            m.Play(c, 0.3f);
            for (int i = 0; i < 2; i++)
            {
                m.Update(0.1f);
                Assert.AreEqual(1f, a.Weight + b.Weight + c.Weight, 1e-5f);
                Assert.Greater(a.Weight, 0f);
                Assert.Greater(b.Weight, 0f);
            }
            m.Update(0.1f);
            Assert.AreEqual(0f, a.Weight);
            Assert.AreEqual(0f, b.Weight);
            Assert.AreEqual(1f, c.Weight);
            Assert.IsFalse(a.IsPlaying);
            Assert.IsFalse(b.IsFading);
        }

        [Test]
        public void ReplayWhileFadingOutKeepsTime()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 4.0));
            var b = m.Add(Clip("b"));
            m.Play(a);
            m.Update(1f);
            m.Play(b, 1f);
            m.Update(0.5f);
            Assert.AreEqual(1.5, a.Time, Eps);
            m.Play(a, 1f);
            Assert.AreEqual(1.5, a.Time, Eps, "still visible, so it carries on");
            m.Update(0.5f);
            Assert.AreEqual(2.0, a.Time, Eps);
            Assert.AreEqual(0.75f, a.Weight, 1e-5f, "half of the way from 0.5 to 1");
        }

        [Test]
        public void HiddenStateStartsFromTheBeginning()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 4.0));
            var b = m.Add(Clip("b"));
            m.Play(a);
            m.Update(1f);
            m.Play(b, 0.5f);
            m.Update(0.6f);
            Assert.AreEqual(0f, a.Weight);
            Assert.AreEqual(0.0, a.Time, Eps);
            m.Play(a, 0.5f);
            m.Update(0.1f);
            Assert.AreEqual(0.1, a.Time, Eps);
        }

        [Test]
        public void PlayFromStartFadesTheOldPoseOutAsACopy()
        {
            var m = new Mixer();
            var attack = m.Add(Clip("attack", 1.0, loop: false));
            m.Play(attack);
            m.Update(0.6f);
            m.PlayFromStart(attack, 0.2f);
            Assert.AreEqual(0.0, attack.Time, Eps);
            Assert.AreEqual(2, m.States.Count);
            var copy = (ClipState)m.States[1];
            Assert.IsTrue(copy.IsFadeCopy);
            Assert.AreEqual("attack", copy.Clip);
            Assert.AreEqual(0.6, copy.Time, Eps);
            m.Update(0.1f);
            Assert.AreEqual(0.5f, copy.Weight, 1e-5f);
            Assert.AreEqual(0.5f, attack.Weight, 1e-5f);
            Assert.AreEqual(0.7, copy.Time, Eps, "the copy keeps moving while it fades");
            m.Update(0.1f);
            Assert.AreEqual(0f, copy.Weight);
            // A second restart reuses the idle copy.
            m.Update(0.3f);
            m.PlayFromStart(attack, 0.2f);
            Assert.AreEqual(2, m.States.Count);
            Assert.AreEqual(0.5, copy.Time, Eps);
        }

        [Test]
        public void PlayFromStartWithoutFadeJustRewinds()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            m.Play(a);
            m.Update(0.4f);
            m.PlayFromStart(a);
            Assert.AreEqual(0.0, a.Time, Eps);
            Assert.AreEqual(1, m.States.Count);
        }

        [Test]
        public void BackwardsPlaysFromTheEnd()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 2.0, loop: false));
            a.Speed = -1f;
            m.PlayFromStart(a);
            Assert.AreEqual(2.0, a.Time, Eps);
            m.Update(1.5f);
            Assert.AreEqual(0.5, a.Time, Eps);
            Assert.IsFalse(a.IsFinished);
            m.Update(1f);
            Assert.IsTrue(a.IsFinished);
        }

        [Test]
        public void FinishedClipStaysFinishedOnPlay()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 0.5, loop: false));
            m.Play(a);
            m.Update(1f);
            Assert.IsTrue(a.IsFinished);
            m.Play(a);
            Assert.IsTrue(a.IsFinished);
            m.PlayFromStart(a);
            Assert.IsFalse(a.IsFinished);
        }

        [Test]
        public void StopFadesEverythingOut()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            m.Play(a);
            m.Stop(0.5f);
            Assert.IsNull(m.Current);
            m.Update(0.25f);
            Assert.AreEqual(0.5f, a.Weight, 1e-5f);
            m.Update(0.25f);
            Assert.AreEqual(0f, a.Weight);
            Assert.IsFalse(a.IsPlaying);
        }

        [Test]
        public void ManualWeightsAndFades()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            var b = m.Add(Clip("b"));
            a.SetWeight(1f);
            b.StartFade(0.5f, 1f);
            m.Update(0.5f);
            Assert.AreEqual(1f, a.Weight);
            Assert.AreEqual(0.25f, b.Weight, 1e-5f);
            Assert.IsTrue(b.IsPlaying);
            Assert.Throws<ArgumentOutOfRangeException>(() => a.SetWeight(1.5f));
        }

        [Test]
        public void RemoveMovesTheLastStateIntoTheGap()
        {
            var host = new RecordingHost();
            var m = new Mixer { Host = host };
            var a = m.Add(Clip("a"));
            var b = m.Add(Clip("b"));
            var c = m.Add(Clip("c"));
            m.Remove(a);
            Assert.AreEqual(0, c.Index);
            Assert.AreEqual(1, b.Index);
            Assert.IsNull(a.Mixer);
            Assert.AreEqual(-1, a.Index);
            CollectionAssert.AreEqual(new[] { "+a", "+b", "+c", "-a@0<c" }, host.Log);
        }

        [Test]
        public void StatesBelongToOneMixer()
        {
            var a = Clip("a");
            new Mixer().Add(a);
            Assert.Throws<ArgumentException>(() => new Mixer().Add(a));
        }

        [Test]
        public void BadNumbersAreRefused()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Update(-1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Update(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Speed = float.NaN);
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Time = double.PositiveInfinity);
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClipState("x", -1, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Play(a, float.NaN));
        }

        [Test]
        public void ZeroLengthClipEndsOnItsFirstFrame()
        {
            var m = new Mixer();
            var pose = m.Add(Clip("pose", 0.0, loop: false));
            int ends = 0;
            pose.Events.OnEnd = () => ends++;
            m.Play(pose);
            m.Update(0.1f);
            m.Update(0.1f);
            Assert.AreEqual(1, ends);
        }

        internal sealed class RecordingHost : IMixerHost
        {
            public readonly List<string> Log = new List<string>();
            public void StateAdded(AnimState state) => Log.Add("+" + state);
            public void StateRemoved(AnimState state, int oldIndex, AnimState moved) => Log.Add("-" + state + "@" + oldIndex + (moved != null ? "<" + moved : ""));
        }
    }
}
