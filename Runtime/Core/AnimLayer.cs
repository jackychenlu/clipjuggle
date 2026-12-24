using System;
using System.Runtime.ExceptionServices;

namespace ClipJuggle
{
    /// <summary>
    /// A second set of states played on top of the first, such as an upper body that waves while the legs keep walking.
    /// It has its own <see cref="Mixer"/> and a weight of its own. While nothing plays on it the weight is 0 and the
    /// layers below show through, so playing the first clip fades the layer in, and stopping fades the layer out.
    /// </summary>
    public sealed class AnimLayer
    {
        float fullWeight = 1f;
        float fadeLeft;
        bool stopping;

        /// <summary>The states of this layer. Use <see cref="Play"/> and <see cref="Stop"/> here rather than on the mixer, so the layer fades too.</summary>
        public Mixer Mixer { get; } = new Mixer();

        /// <summary>How much this layer covers the ones below, from 0 to 1.</summary>
        public float Weight { get; private set; }

        /// <summary>The weight a fade is moving towards.</summary>
        public float TargetWeight { get; private set; }

        /// <summary>Seconds until the layer's own fade ends. 0 when no fade runs.</summary>
        public float FadeTimeLeft => fadeLeft;

        /// <summary>The weight that <see cref="Play"/> brings the layer to. 1 covers the layers below completely (within the mask).</summary>
        public float FullWeight
        {
            get => fullWeight;
            set
            {
                Check(value, nameof(value));
                fullWeight = value;
            }
        }

        /// <summary>
        /// Plays <paramref name="state"/> on this layer. If the layer is empty the state is there at once and the layer
        /// fades in; otherwise the states cross-fade as in <see cref="Mixer.Play"/>.
        /// </summary>
        public AnimState Play(AnimState state, float fadeDuration = 0f) => PlayState(state, fadeDuration, false);

        /// <summary>Like <see cref="Play"/>, but from the state's beginning. See <see cref="Mixer.PlayFromStart"/>.</summary>
        public AnimState PlayFromStart(AnimState state, float fadeDuration = 0f) => PlayState(state, fadeDuration, true);

        AnimState PlayState(AnimState state, float fadeDuration, bool fromStart)
        {
            // Fading a state in over nothing would mix it with the rig's default pose, so an empty layer fades as a whole.
            bool empty = Weight == 0f || !AnyVisible();
            float stateFade = empty && fadeDuration > 0f ? 0f : fadeDuration;
            if (fromStart) Mixer.PlayFromStart(state, stateFade);
            else Mixer.Play(state, stateFade);
            if (empty) Weight = 0f;
            StartFade(fullWeight, fadeDuration);
            return state;
        }

        bool AnyVisible()
        {
            var states = Mixer.States;
            for (int i = 0; i < states.Count; i++) if (states[i].Weight > 0f) return true;
            return false;
        }

        /// <summary>Fades the layer out over <paramref name="fadeDuration"/> seconds, or at once with 0, and then stops its states.
        /// Its events stay quiet meanwhile, except for states with <see cref="EventList.FireWhileFadingOut"/>.</summary>
        public void Stop(float fadeDuration = 0f)
        {
            StartFade(0f, fadeDuration);
            stopping = true;
            Mixer.quiet = true;
            if (Weight == 0f) Finish();
        }

        void Finish()
        {
            stopping = false;
            Mixer.quiet = false;
            Mixer.Stop();
        }

        /// <summary>Sets the layer's weight now and stops its fade. The states keep playing, also at 0.</summary>
        public void SetWeight(float weight)
        {
            Check(weight, nameof(weight));
            stopping = false;
            Mixer.quiet = false;
            Weight = weight;
            TargetWeight = weight;
            fadeLeft = 0f;
        }

        /// <summary>Moves the layer's weight to <paramref name="target"/> over <paramref name="duration"/> seconds. The states keep playing, also at 0.</summary>
        public void StartFade(float target, float duration)
        {
            Check(target, nameof(target));
            if (float.IsNaN(duration) || float.IsInfinity(duration)) throw new ArgumentOutOfRangeException(nameof(duration), "The fade must be a finite number of seconds.");
            if (duration <= 0f || Weight == target)
            {
                SetWeight(target);
                return;
            }
            stopping = false;
            Mixer.quiet = false;
            TargetWeight = target;
            fadeLeft = duration;
        }

        static void Check(float weight, string name)
        {
            if (!(weight >= 0f && weight <= 1f)) throw new ArgumentOutOfRangeException(name, "Weight must be between 0 and 1.");
        }

        /// <summary>Advances the states, their events and the layer's fade. An exception from a callback is thrown at the end.</summary>
        public void Update(float deltaTime)
        {
            ExceptionDispatchInfo failure = null;
            long frame = Mixer.FrameCount;
            try { Mixer.Update(deltaTime); }
            catch (Exception e)
            {
                // Not a callback error: the frame never ran.
                if (Mixer.FrameCount == frame) throw;
                failure = ExceptionDispatchInfo.Capture(e);
            }
            if (fadeLeft > 0f)
            {
                // Within a microsecond counts as done, as for states.
                if (deltaTime >= fadeLeft - 1e-6f)
                {
                    Weight = TargetWeight;
                    fadeLeft = 0f;
                }
                else
                {
                    Weight += (TargetWeight - Weight) * (deltaTime / fadeLeft);
                    fadeLeft -= deltaTime;
                }
            }
            if (stopping && Weight == 0f) Finish();
            failure?.Throw();
        }
    }
}
