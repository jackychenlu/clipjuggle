// A layer on top of the base layer of a ClipJuggler.
// This file has only been compiled against a stand-in for Unity's API, never in a Unity editor. See the README.
using UnityEngine;
using UnityEngine.Playables;

namespace ClipJuggle
{
    /// <summary>
    /// Clips played on top of the ones below, such as a reload on the upper body while the legs run. Made by
    /// <see cref="ClipJuggler.AddLayer"/>. Each layer has its own states: the same clip can play on two layers at once.
    /// <code>
    /// var upper = juggler.AddLayer(upperBodyMask);
    /// upper.GetState(reload).Events.OnEnd = () => upper.Stop(0.2f);
    /// upper.PlayFromStart(reload, 0.1f);
    /// </code>
    /// </summary>
    public sealed class JuggleLayer
    {
        internal readonly LayerGraph Body;
        internal float sentWeight;

        internal JuggleLayer(PlayableGraph graph, AvatarMask mask, bool additive)
        {
            Mask = mask;
            IsAdditive = additive;
            Body = new LayerGraph(graph, Core.Mixer);
        }

        /// <summary>The layer without its Unity side: the weight, the fade and the mixer.</summary>
        public AnimLayer Core { get; } = new AnimLayer();

        public Mixer Mixer => Core.Mixer;

        /// <summary>The parts of the body this layer moves, or null for all of it.</summary>
        public AvatarMask Mask { get; }

        /// <summary>True when the layer is added to the pose below instead of replacing it.</summary>
        public bool IsAdditive { get; }

        /// <summary>How much the layer covers the ones below. 0 while nothing has been played on it.</summary>
        public float Weight => Core.Weight;

        /// <summary>The weight Play brings the layer to. 1 by default.</summary>
        public float FullWeight { get => Core.FullWeight; set => Core.FullWeight = value; }

        /// <summary>The state for <paramref name="clip"/> on this layer, made the first time it is asked for.</summary>
        public ClipState GetState(AnimationClip clip) => Body.GetState(clip);

        /// <summary>Fades to <paramref name="clip"/>. On an empty layer the whole layer fades in.</summary>
        public ClipState Play(AnimationClip clip, float fadeDuration = 0f) => (ClipState)Core.Play(GetState(clip), fadeDuration);

        /// <summary>Plays <paramref name="clip"/> from its start, fading out the pose it had if it was visible.</summary>
        public ClipState PlayFromStart(AnimationClip clip, float fadeDuration = 0f) => (ClipState)Core.PlayFromStart(GetState(clip), fadeDuration);

        public T Play<T>(T state, float fadeDuration = 0f) where T : AnimState => (T)Core.Play(state, fadeDuration);
        public T PlayFromStart<T>(T state, float fadeDuration = 0f) where T : AnimState => (T)Core.PlayFromStart(state, fadeDuration);

        /// <summary>Fades the layer out, so the ones below show again, and then stops its states.</summary>
        public void Stop(float fadeDuration = 0f) => Core.Stop(fadeDuration);

        /// <summary>Sets the layer's weight now. The states keep playing.</summary>
        public void SetWeight(float weight) => Core.SetWeight(weight);

        /// <summary>Fades the layer's weight. The states keep playing, also at 0.</summary>
        public void StartFade(float target, float duration) => Core.StartFade(target, duration);

        /// <summary>Like <see cref="ClipJuggler.CreateBlend1D"/>, on this layer.</summary>
        public Blend1D CreateBlend1D(params (AnimationClip clip, float threshold)[] clips) => Body.CreateBlend1D(clips);

        /// <summary>Like <see cref="ClipJuggler.CreateBlend2D"/>, on this layer.</summary>
        public Blend2D CreateBlend2D(params (AnimationClip clip, Vector2 position)[] clips) => Body.CreateBlend2D(clips);

        /// <summary>Removes a state of this layer and its playables.</summary>
        public void Remove(AnimState state) => Body.Remove(state);
    }
}
