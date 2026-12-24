using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;

namespace ClipJuggle
{
    /// <summary>Told about states as they come and go, so it can build or tear down the real animation graph.</summary>
    public interface IMixerHost
    {
        void StateAdded(AnimState state);

        /// <summary>The state left index <paramref name="oldIndex"/>. If <paramref name="moved"/> is not null, the last state moved into that index.</summary>
        void StateRemoved(AnimState state, int oldIndex, AnimState moved);
    }

    /// <summary>
    /// Holds the states of one character and works out, each frame, their weights, times and events.
    /// It knows nothing about Unity; the <c>ClipJuggler</c> component feeds its results into a PlayableGraph.
    /// </summary>
    public sealed class Mixer
    {
        readonly List<AnimState> states = new List<AnimState>();
        readonly List<double> before = new List<double>();
        readonly List<int> versions = new List<int>();
        IMixerHost host;
        // True from this frame's advance until the host has copied it: a jump made meanwhile is already at its new time.
        internal bool advanced;
        internal bool quiet; // set while the whole layer fades out
        bool updating;
        ExceptionDispatchInfo failure;

        public IReadOnlyList<AnimState> States => states;

        /// <summary>The state given to the last Play call, or null.</summary>
        public AnimState Current { get; private set; }

        /// <summary>Number of finished updates.</summary>
        public long FrameCount { get; private set; }

        public IMixerHost Host
        {
            get => host;
            set
            {
                if (host == value) return;
                if (host != null && states.Count > 0) throw new InvalidOperationException("Set the host before adding states.");
                host = value;
            }
        }

        /// <summary>Adds a state. Each state can belong to one mixer.</summary>
        public T Add<T>(T state) where T : AnimState
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (state.mixer == this) return state;
            if (state.mixer != null) throw new ArgumentException("This state already belongs to another mixer.", nameof(state));
            if (state is ClipState c && c.parent != null) throw new ArgumentException("This clip state is part of a blend; play the blend instead.", nameof(state));
            state.mixer = this;
            state.index = states.Count;
            states.Add(state);
            before.Add(0);
            versions.Add(0);
            state.Rewind();
            host?.StateAdded(state);
            return state;
        }

        /// <summary>Removes a state. The last state takes its index.</summary>
        public void Remove(AnimState state)
        {
            if (state == null || state.mixer != this) return;
            int i = state.index;
            int last = states.Count - 1;
            AnimState moved = null;
            if (i != last)
            {
                moved = states[last];
                states[i] = moved;
                moved.index = i;
                before[i] = before[last];
                versions[i] = versions[last];
            }
            states.RemoveAt(last);
            before.RemoveAt(last);
            versions.RemoveAt(last);
            state.mixer = null;
            state.index = -1;
            if (Current == state) Current = null;
            host?.StateRemoved(state, i, moved);
        }

        /// <summary>
        /// Fades <paramref name="state"/> in and every other state out over <paramref name="fadeDuration"/> seconds, so that
        /// all of them finish together and the weights keep adding up to the same total. 0 switches at once.
        /// The state keeps its time if it is still visible; a state that had faded out completely starts from the beginning.
        /// </summary>
        public AnimState Play(AnimState state, float fadeDuration = 0f)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (float.IsNaN(fadeDuration) || float.IsInfinity(fadeDuration)) throw new ArgumentOutOfRangeException(nameof(fadeDuration), "The fade must be a finite number of seconds.");
            if (state.mixer != this) Add(state);
            Current = state;
            bool fade = fadeDuration > 0f;
            foreach (var s in states)
            {
                float target = s == state ? 1f : 0f;
                s.TargetWeight = target;
                if (!fade || s.Weight == target)
                {
                    s.Weight = target;
                    s.fadeLeft = 0f;
                    if (target == 0f) Hide(s);
                }
                else s.fadeLeft = fadeDuration;
            }
            state.IsPlaying = true;
            return state;
        }

        /// <summary>
        /// Plays <paramref name="state"/> from its beginning. If it is visible and there is a fade, its current pose fades
        /// out as a copy while the state itself fades in from the start, so a repeated attack doesn't snap.
        /// Blends have no copy: a visible blend jumps back to its start instead.
        /// </summary>
        public AnimState PlayFromStart(AnimState state, float fadeDuration = 0f)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (state.mixer != this) Add(state);
            if (fadeDuration > 0f && state.Weight > 0f && state is ClipState clip)
            {
                var copy = GetFadeCopy(clip);
                copy.Weight = clip.Weight;
                copy.Speed = clip.Speed;
                copy.IsPlaying = clip.IsPlaying;
                copy.JumpTo(clip.time);
                clip.Weight = 0f;
            }
            state.Rewind();
            return Play(state, fadeDuration);
        }

        ClipState GetFadeCopy(ClipState source)
        {
            foreach (var s in states)
                if (s.IsFadeCopy && s.Weight == 0f && s.TargetWeight == 0f && s is ClipState c && Equals(c.Clip, source.Clip) && c.Length == source.Length && c.IsLooping == source.IsLooping)
                    return c;
            var copy = new ClipState(source.Clip, source.Length, source.IsLooping) { IsFadeCopy = true, Key = source.Key };
            return Add(copy);
        }

        /// <summary>Fades every state out over <paramref name="fadeDuration"/> seconds, or at once with 0.</summary>
        public void Stop(float fadeDuration = 0f)
        {
            Current = null;
            foreach (var s in states)
            {
                if (fadeDuration > 0f) s.StartFade(0f, fadeDuration);
                else
                {
                    s.SetWeight(0f);
                    Hide(s);
                }
            }
        }

        static void Hide(AnimState s)
        {
            if (s.IsPlaying || !s.AtStart) s.Rewind();
            s.IsPlaying = false;
        }

        /// <summary>
        /// Moves time on by <paramref name="deltaTime"/> seconds: advances playing states, fires the events they pass,
        /// then moves the fades. An exception from a callback is thrown at the end, after the frame is complete.
        /// </summary>
        public void Update(float deltaTime)
        {
            if (updating) throw new InvalidOperationException("Update can't be called from inside an event callback.");
            if (!(deltaTime >= 0f) || float.IsInfinity(deltaTime)) throw new ArgumentOutOfRangeException(nameof(deltaTime), "The frame time must be zero or more seconds.");
            updating = true;
            advanced = false;
            failure = null;
            try
            {
                int n = states.Count;
                for (int i = 0; i < n; i++)
                {
                    var s = states[i];
                    before[i] = s.GetNormalizedTime();
                    versions[i] = s.jumpVersion;
                    s.Advance(deltaTime, s.IsPlaying);
                }
                advanced = true;

                // Events. States added by a callback start next frame; a state that jumped is skipped.
                for (int i = 0; i < n && i < states.Count; i++)
                {
                    var s = states[i];
                    // A state that a callback made jump this frame already sits at its new time; it fires from there next frame.
                    if (!s.IsPlaying || s.jumpVersion != versions[i]) continue;
                    bool fromJump = s.startInclusive;
                    s.startInclusive = false;
                    if (s.Events.Empty || !CanFire(s)) continue;
                    // Right after a jump (a start, a rewind or a set time) an event exactly at the jump point fires too.
                    s.Events.Fire(before[i], s.GetNormalizedTime(), fromJump, s.IsLooping, this);
                }

                for (int i = 0; i < states.Count; i++)
                {
                    var s = states[i];
                    if (s.fadeLeft > 0f)
                    {
                        s.StepFade(deltaTime);
                        if (s.fadeLeft == 0f && s.Weight == 0f) Hide(s);
                    }
                    s.AfterWeights();
                }
                FrameCount++;
            }
            finally
            {
                updating = false;
            }
            var f = failure;
            failure = null;
            f?.Throw();
        }

        /// <summary>Hosts call this after copying the frame into the real graph, to clear the time jumps.</summary>
        public void AfterSync()
        {
            advanced = false;
            foreach (var s in states) s.ClearJumps();
        }

        internal bool CanFire(AnimState s) => !s.IsFadeCopy && (s.TargetWeight > 0f && !quiet || s.Events.FireWhileFadingOut);

        internal void Invoke(Action callback)
        {
            try { callback(); }
            catch (Exception e)
            {
                if (failure == null) failure = ExceptionDispatchInfo.Capture(e);
            }
        }
    }
}
