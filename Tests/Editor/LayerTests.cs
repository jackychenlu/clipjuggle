using System;
using NUnit.Framework;

namespace ClipJuggle.Tests
{
    public class LayerTests
    {
        static ClipState Clip(float length = 1f, bool loop = true) => new ClipState("clip", length, loop);

        [Test]
        public void FirstPlayFadesTheLayerNotTheState()
        {
            var layer = new AnimLayer();
            var wave = layer.Play(Clip(), 0.4f);
            Assert.AreEqual(1f, wave.Weight, "the state is complete at once, so it never mixes with the default pose");
            Assert.AreEqual(0f, layer.Weight);
            layer.Update(0.1f);
            Assert.AreEqual(0.25f, layer.Weight, 1e-5f);
            layer.Update(0.3f);
            Assert.AreEqual(1f, layer.Weight);
            Assert.AreEqual(0f, layer.FadeTimeLeft);
            Assert.AreEqual(0.4, wave.Time, 1e-6);
        }

        [Test]
        public void SecondPlayCrossFadesTheStates()
        {
            var layer = new AnimLayer();
            var a = layer.Play(Clip());
            Assert.AreEqual(1f, layer.Weight, "no fade: there at once");
            var b = layer.Play(Clip(), 0.2f);
            layer.Update(0.1f);
            Assert.AreEqual(1f, layer.Weight);
            Assert.AreEqual(0.5f, a.Weight, 1e-5f);
            Assert.AreEqual(0.5f, b.Weight, 1e-5f);
        }

        [Test]
        public void StopFadesTheLayerAndThenItsStates()
        {
            var layer = new AnimLayer();
            var a = layer.Play(Clip());
            layer.Update(0.1f);
            layer.Stop(0.2f);
            layer.Update(0.1f);
            Assert.AreEqual(0.5f, layer.Weight, 1e-5f);
            Assert.AreEqual(1f, a.Weight, "the pose holds while the layer fades");
            Assert.IsTrue(a.IsPlaying);
            layer.Update(0.1f);
            Assert.AreEqual(0f, layer.Weight);
            Assert.AreEqual(0f, a.Weight);
            Assert.IsFalse(a.IsPlaying);
            Assert.AreEqual(0.0, a.Time);
        }

        [Test]
        public void PlayDuringTheFadeOutBringsTheLayerBack()
        {
            var layer = new AnimLayer();
            var a = layer.Play(Clip(10f));
            layer.Update(0.5f);
            layer.Stop(0.2f);
            layer.Update(0.1f);
            layer.Play(a, 0.1f);
            Assert.AreEqual(0.5f, layer.Weight, 1e-5f, "no jump");
            layer.Update(0.1f);
            Assert.AreEqual(1f, layer.Weight);
            layer.Update(1f);
            Assert.IsTrue(a.IsPlaying, "the earlier stop is forgotten");
            Assert.AreEqual(1.7, a.Time, 1e-5);
        }

        [Test]
        public void EventsAreQuietWhileTheLayerFadesOut()
        {
            var layer = new AnimLayer();
            var a = Clip();
            var loud = 0;
            var quiet = 0;
            a.Events.Add(0.5, () => quiet++);
            layer.Play(a);
            layer.Update(0.4f);
            layer.Stop(0.5f);
            layer.Update(0.2f);
            Assert.AreEqual(0, quiet);

            var b = Clip();
            b.Events.FireWhileFadingOut = true;
            b.Events.Add(0.5, () => loud++);
            layer.Play(b);
            layer.Update(0.4f);
            layer.Stop(0.5f);
            layer.Update(0.2f);
            Assert.AreEqual(1, loud);

            layer.Play(a);
            layer.Update(0.6f);
            Assert.AreEqual(1, quiet, "events are back after playing again");
        }

        [Test]
        public void StoppingFromTheEndEventPlaysOnce()
        {
            var layer = new AnimLayer();
            var reload = Clip(1f, loop: false);
            int ends = 0;
            reload.Events.OnEnd = () => { ends++; layer.Stop(0.2f); };
            layer.PlayFromStart(reload, 0.1f);
            for (int i = 0; i < 60; i++) layer.Update(0.05f);
            Assert.AreEqual(1, ends);
            Assert.AreEqual(0f, layer.Weight);
            layer.PlayFromStart(reload, 0.1f);
            for (int i = 0; i < 60; i++) layer.Update(0.05f);
            Assert.AreEqual(2, ends);
        }

        [Test]
        public void FullWeightLimitsTheLayer()
        {
            var layer = new AnimLayer { FullWeight = 0.6f };
            layer.Play(Clip(), 0.1f);
            layer.Update(0.2f);
            Assert.AreEqual(0.6f, layer.Weight, 1e-6f);
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.FullWeight = 1.5f);
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.SetWeight(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.StartFade(1f, float.NaN));
        }

        [Test]
        public void FadingToZeroByHandKeepsTheStatesPlaying()
        {
            var layer = new AnimLayer();
            var a = layer.Play(Clip(10f));
            layer.StartFade(0f, 0.1f);
            layer.Update(0.5f);
            Assert.AreEqual(0f, layer.Weight);
            Assert.IsTrue(a.IsPlaying);
            Assert.AreEqual(0.5, a.Time, 1e-6);
        }

        [Test]
        public void CallbackErrorsDoNotStopTheFade()
        {
            var layer = new AnimLayer();
            var a = Clip();
            a.Events.Add(0.05, () => throw new InvalidOperationException("boom"));
            layer.Play(a, 0.2f);
            Assert.Throws<InvalidOperationException>(() => layer.Update(0.1f));
            Assert.AreEqual(0.5f, layer.Weight, 1e-5f);
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.Update(-1f));
            Assert.AreEqual(0.5f, layer.Weight, 1e-5f, "a frame that never ran moves nothing");
        }
    }
}
