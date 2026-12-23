// ClipJuggle core. Nothing in Runtime/Core uses UnityEngine, so it compiles and is tested in plain .NET too.
using System;

namespace ClipJuggle
{
    /// <summary>
    /// Something the mixer can play: one clip (<see cref="ClipState"/>) or a blend of clips (<see cref="BlendState"/>).
    /// Times are in seconds. Normalized time is time divided by length, so 1 is the end of the first pass.
    /// </summary>
    public abstract class AnimState
    {
        internal Mixer mixer;
        internal int index = -1;
        internal double time;
        internal int jumpVersion;
        internal bool startInclusive;
        float speed = 1f;

        protected AnimState()
        {
            Events = new EventList(this);
        }

        /// <summary>The mixer this state belongs to, or null after it was removed.</summary>
        public Mixer Mixer => mixer;

        /// <summary>Position in <see cref="Mixer.States"/>. Hosts use it as the input port of the root mixer.</summary>
        public int Index => index;

        /// <summary>Anything you want to find the state by, such as the clip. The Unity component sets it to the clip.</summary>
        public object Key { get; set; }

        /// <summary>How much this state counts in the final pose, from 0 to 1.</summary>
        public float Weight { get; internal set; }

        /// <summary>The weight a fade is moving towards.</summary>
        public float TargetWeight { get; internal set; }

        internal float fadeLeft;

        /// <summary>How fast the weight is moving towards <see cref="TargetWeight"/>, in weight per second. 0 when no fade runs.</summary>
        public float FadeSpeed => fadeLeft > 0f ? Math.Abs(TargetWeight - Weight) / fadeLeft : 0f;

        /// <summary>Seconds until the current fade ends. 0 when no fade runs.</summary>
        public float FadeTimeLeft => fadeLeft;

        /// <summary>True while time moves. A state stops when it fades out completely, and rewinds then.</summary>
        public bool IsPlaying { get; internal set; }

        public bool IsFading => fadeLeft > 0f && Weight != TargetWeight;

        /// <summary>A copy made by <see cref="Mixer.PlayFromStart"/> so the old pose can fade out. It has no events.</summary>
        public bool IsFadeCopy { get; internal set; }

        /// <summary>Playback rate. 1 is normal, 2 is twice as fast, negative plays backwards.</summary>
        public float Speed
        {
            get => speed;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), "Speed must be a finite number.");
                speed = value;
            }
        }

        /// <summary>Length of one pass in seconds. A blend's length depends on its weights.</summary>
        public abstract double Length { get; }

        public abstract bool IsLooping { get; }

        /// <summary>Seconds since the start. It keeps growing past the length; a looping clip wraps when it is sampled.</summary>
        public double Time
        {
            get => GetTime();
            set
            {
                if (double.IsNaN(value) || double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), "Time must be a finite number.");
                JumpTo(value);
            }
        }

        public double NormalizedTime
        {
            get => GetNormalizedTime();
            set
            {
                if (double.IsNaN(value) || double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), "Normalized time must be a finite number.");
                JumpToNormalized(value);
            }
        }

        /// <summary>True when a clip that doesn't loop has reached its end in the direction it plays.</summary>
        public bool IsFinished => !IsLooping && (speed >= 0f ? GetNormalizedTime() >= 1.0 : GetNormalizedTime() <= 0.0);

        /// <summary>Callbacks at points of this state's normalized time, and when it ends.</summary>
        public EventList Events { get; }

        internal virtual double GetTime() => time;
        internal virtual double GetNormalizedTime()
        {
            double length = Length;
            return length > 0 ? time / length : (time > 0 ? 1.0 : 0.0);
        }

        internal virtual void JumpTo(double value)
        {
            time = value;
            jumpVersion++;
            startInclusive = true;
            OnJump();
        }

        internal virtual void JumpToNormalized(double value) => JumpTo(value * Length);

        internal abstract void OnJump();
        internal abstract void Advance(float deltaTime, bool playing);
        internal virtual void AfterWeights() { }
        internal abstract void ClearJumps();

        internal bool AtStart => Speed >= 0f ? GetNormalizedTime() == 0.0 : GetNormalizedTime() == 1.0;

        internal void Rewind()
        {
            if (speed >= 0f) JumpToNormalized(0.0);
            else JumpToNormalized(1.0);
        }

        /// <summary>Sets the weight now and stops any fade.</summary>
        public void SetWeight(float weight)
        {
            if (!(weight >= 0f && weight <= 1f)) throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be between 0 and 1.");
            Weight = weight;
            TargetWeight = weight;
            fadeLeft = 0f;
            if (weight > 0f) IsPlaying = true;
        }

        // Moves a running fade on. Weights move in straight lines and every fade started together ends together.
        internal void StepFade(float deltaTime)
        {
            if (fadeLeft <= 0f) return;
            // Within a microsecond counts as done, so float rounding never leaves a sliver of weight behind.
            if (deltaTime >= fadeLeft - 1e-6f)
            {
                Weight = TargetWeight;
                fadeLeft = 0f;
                return;
            }
            Weight += (TargetWeight - Weight) * (deltaTime / fadeLeft);
            fadeLeft -= deltaTime;
        }

        /// <summary>Moves the weight to <paramref name="target"/> over <paramref name="duration"/> seconds, without touching other states.</summary>
        public void StartFade(float target, float duration)
        {
            if (!(target >= 0f && target <= 1f)) throw new ArgumentOutOfRangeException(nameof(target), "Weight must be between 0 and 1.");
            if (!(duration > 0f))
            {
                SetWeight(target);
                return;
            }
            TargetWeight = target;
            fadeLeft = duration;
            if (target > 0f) IsPlaying = true;
        }

        public override string ToString() => Key != null ? Key.ToString() : GetType().Name;
    }
}
