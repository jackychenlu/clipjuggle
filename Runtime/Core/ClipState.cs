using System;

namespace ClipJuggle
{
    /// <summary>One animation clip. Hosts read <see cref="FrameSpeed"/>, <see cref="TimeJumped"/> and <see cref="SyncTime"/>
    /// after each <see cref="Mixer.Update"/> to drive the real clip, so that its time matches <see cref="AnimState.Time"/>.</summary>
    public sealed class ClipState : AnimState
    {
        readonly double length;
        readonly bool looping;
        internal BlendState parent;

        /// <param name="clip">The clip itself. The core never looks inside it; the Unity component passes an AnimationClip.</param>
        /// <param name="length">Length in seconds.</param>
        /// <param name="looping">Whether the clip loops.</param>
        public ClipState(object clip, double length, bool looping)
        {
            if (!(length >= 0) || double.IsInfinity(length)) throw new ArgumentOutOfRangeException(nameof(length), "Length must be zero or more seconds.");
            Clip = clip;
            this.length = length;
            this.looping = looping;
            Key = clip;
        }

        public object Clip { get; }
        public override double Length => length;
        public override bool IsLooping => looping;

        /// <summary>The blend this clip is part of, or null when it is played on its own.</summary>
        public BlendState Parent => parent;

        /// <summary>Speed the host should give the clip for the frame that was just updated.
        /// It includes the blend's speed and its time stretch, and is 0 when the clip is stopped.</summary>
        public float FrameSpeed { get; internal set; }

        /// <summary>True when the time jumped since the host last synced. The host should then set the clip's time to <see cref="SyncTime"/> before it advances the clip by one frame at <see cref="FrameSpeed"/>.</summary>
        public bool TimeJumped { get; internal set; }

        /// <summary>The time to set on the real clip before this frame's advance. Only meaningful when <see cref="TimeJumped"/> is true.</summary>
        public double SyncTime { get; internal set; }

        Mixer OwnerMixer => parent != null ? parent.mixer : mixer;

        internal override void OnJump()
        {
            SyncTime = time;
            TimeJumped = true;
            // A jump made from an event callback happens after this frame's advance, so the host must not advance again.
            var m = OwnerMixer;
            if (m != null && m.advanced) FrameSpeed = 0f;
        }

        internal override void Advance(float deltaTime, bool playing) => AdvanceAt(deltaTime, playing ? Speed : 0f);

        internal void AdvanceAt(float deltaTime, float rate)
        {
            FrameSpeed = rate;
            if (rate != 0f) time += (double)deltaTime * rate;
        }

        internal override void ClearJumps() => TimeJumped = false;
    }
}
