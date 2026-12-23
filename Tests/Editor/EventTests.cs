using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ClipJuggle.Tests
{
    public class EventTests
    {
        static ClipState Clip(string name, double length = 1.0, bool loop = true) => new ClipState(name, length, loop);

        [Test]
        public void EventsFireOnceInTimeOrder()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 2.0, loop: false));
            var log = new List<string>();
            a.Events.Add(0.5, () => log.Add("mid"));
            a.Events.Add(0.25, () => log.Add("quarter"));
            a.Events.Add(0.5, () => log.Add("mid2"));
            a.Events.OnEnd = () => log.Add("end");
            m.Play(a);
            m.Update(0.4f);
            CollectionAssert.IsEmpty(log);
            m.Update(0.6f);
            CollectionAssert.AreEqual(new[] { "quarter", "mid", "mid2" }, log);
            m.Update(1.5f);
            CollectionAssert.AreEqual(new[] { "quarter", "mid", "mid2", "end" }, log);
            m.Update(1f);
            Assert.AreEqual(4, log.Count, "a clip that doesn't loop ends once");
        }

        [Test]
        public void EventAtZeroFiresOnTheFirstFrame()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 1.0, loop: false));
            int hits = 0;
            a.Events.Add(0, () => hits++);
            m.Play(a);
            m.Update(0.1f);
            m.Update(0.1f);
            Assert.AreEqual(1, hits);
            m.PlayFromStart(a);
            m.Update(0.1f);
            Assert.AreEqual(2, hits);
        }

        [Test]
        public void EventAtZeroFiresEvenWhenTheFirstFrameIsEmpty()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            int hits = 0;
            a.Events.Add(0, () => hits++);
            m.Play(a);
            m.Update(0f);
            m.Update(0f);
            Assert.AreEqual(1, hits);
        }

        [Test]
        public void LoopsFireEveryPass()
        {
            var m = new Mixer();
            var walk = m.Add(Clip("walk", 1.0));
            var log = new List<string>();
            walk.Events.Add(0.2, () => log.Add("left"));
            walk.Events.Add(0.7, () => log.Add("right"));
            walk.Events.OnEnd = () => log.Add("loop");
            m.Play(walk);
            m.Update(0.5f);
            m.Update(1.0f);
            CollectionAssert.AreEqual(new[] { "left", "right", "loop", "left" }, log);
            log.Clear();
            m.Update(2.25f); // 1.5 -> 3.75
            CollectionAssert.AreEqual(new[] { "right", "loop", "left", "right", "loop", "left", "right" }, log);
        }

        [Test]
        public void HugeFramesReportAtMostSixteenPasses()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 0.01));
            int ends = 0;
            a.Events.OnEnd = () => ends++;
            m.Play(a);
            m.Update(10f);
            Assert.AreEqual(EventList.MaxPassesPerFrame, ends);
        }

        [Test]
        public void BackwardsFiresInReverseAndEndsAtZero()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 1.0, loop: false));
            a.Speed = -1f;
            var log = new List<string>();
            a.Events.Add(0.2, () => log.Add("0.2"));
            a.Events.Add(0.8, () => log.Add("0.8"));
            a.Events.OnEnd = () => log.Add("end");
            m.PlayFromStart(a);
            m.Update(0.5f);
            CollectionAssert.AreEqual(new[] { "0.8" }, log);
            m.Update(0.6f);
            CollectionAssert.AreEqual(new[] { "0.8", "0.2", "end" }, log);
        }

        [Test]
        public void BackwardsLoopsFireEveryPass()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 1.0));
            a.Speed = -1f;
            var log = new List<string>();
            a.Events.Add(0.5, () => log.Add("half"));
            a.Events.OnEnd = () => log.Add("end");
            m.PlayFromStart(a); // starts at normalized 1
            m.Update(1.75f); // 1 -> -0.75
            CollectionAssert.AreEqual(new[] { "half", "end", "half" }, log);
        }

        [Test]
        public void OnlyTheIncomingStateFiresDuringAFade()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            var b = m.Add(Clip("b"));
            int aHits = 0, bHits = 0;
            a.Events.Add(0.5, () => aHits++);
            b.Events.Add(0.1, () => bHits++);
            m.Play(a);
            m.Update(0.4f);
            m.Play(b, 1f);
            m.Update(0.2f); // a goes 0.4 -> 0.6 while fading out
            Assert.AreEqual(0, aHits);
            Assert.AreEqual(1, bHits);
        }

        [Test]
        public void FireWhileFadingOutLetsTheOldStateSpeak()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            var b = m.Add(Clip("b"));
            int aHits = 0;
            a.Events.Add(0.5, () => aHits++);
            a.Events.FireWhileFadingOut = true;
            m.Play(a);
            m.Update(0.4f);
            m.Play(b, 1f);
            m.Update(0.2f);
            Assert.AreEqual(1, aHits);
        }

        [Test]
        public void SwitchingFromACallbackStopsTheOldStatesEvents()
        {
            var m = new Mixer();
            var attack = m.Add(Clip("attack", 1.0, loop: false));
            var idle = m.Add(Clip("idle"));
            var log = new List<string>();
            attack.Events.Add(0.3, () => { log.Add("hit"); m.Play(idle, 0.2f); });
            attack.Events.Add(0.4, () => log.Add("late"));
            m.Play(attack);
            m.Update(0.5f);
            CollectionAssert.AreEqual(new[] { "hit" }, log);
            Assert.AreSame(idle, m.Current);
        }

        [Test]
        public void JumpFromACallbackIsNotAdvancedAgain()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 1.0, loop: false));
            var b = m.Add(Clip("b"));
            int bStarts = 0;
            b.Events.Add(0, () => bStarts++);
            a.Events.OnEnd = () => m.PlayFromStart(b);
            m.Play(a);
            m.Update(0.6f);
            m.Update(0.6f);
            Assert.AreEqual(0.0, b.Time, 1e-9, "b starts now, at 0");
            Assert.AreEqual(0f, b.FrameSpeed, "the host must not advance b in this frame");
            Assert.IsTrue(b.TimeJumped);
            Assert.AreEqual(0, bStarts);
            m.AfterSync();
            m.Update(0.1f);
            Assert.AreEqual(1, bStarts, "b's event at 0 fires on its first real frame");
            Assert.AreEqual(1f, b.FrameSpeed);
        }

        [Test]
        public void ExceptionsWaitForTheEndOfTheFrame()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            var b = m.Add(Clip("b"));
            int later = 0;
            a.Events.Add(0.1, () => throw new InvalidOperationException("boom"));
            a.Events.Add(0.2, () => later++);
            m.Play(a);
            m.Play(b, 1f);
            a.Events.FireWhileFadingOut = true;
            var e = Assert.Throws<InvalidOperationException>(() => m.Update(0.5f));
            Assert.AreEqual("boom", e.Message);
            Assert.AreEqual(1, later);
            Assert.AreEqual(0.5f, b.Weight, 1e-5f, "the fade still moved");
            Assert.AreEqual(1, m.FrameCount);
        }

        [Test]
        public void ChangingTheListFromACallbackStopsThisFrame()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            int second = 0;
            a.Events.Add(0.1, () => a.Events.Remove(Second));
            a.Events.Add(0.2, Second);
            void Second() => second++;
            m.Play(a);
            m.Update(0.5f);
            Assert.AreEqual(0, second);
            Assert.AreEqual(1, a.Events.Count);
        }

        [Test]
        public void UpdateFromACallbackIsRefused()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a"));
            a.Events.Add(0.1, () => m.Update(0.1f));
            m.Play(a);
            Assert.Throws<InvalidOperationException>(() => m.Update(0.5f));
        }

        [Test]
        public void EventTimesAreNormalized()
        {
            var a = Clip("a");
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Events.Add(1.5, () => { }));
            Assert.Throws<ArgumentNullException>(() => a.Events.Add(0.5, null));
        }

        [Test]
        public void FadeCopiesHaveNoEvents()
        {
            var m = new Mixer();
            var a = m.Add(Clip("a", 1.0, loop: false));
            int hits = 0;
            a.Events.Add(0.7, () => hits++);
            m.Play(a);
            m.Update(0.5f);
            m.PlayFromStart(a, 0.5f);
            m.Update(0.3f); // the copy passes 0.7, a goes 0 -> 0.3
            Assert.AreEqual(0, hits);
        }
    }
}
