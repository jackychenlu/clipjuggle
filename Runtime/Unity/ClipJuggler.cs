// The Unity side of ClipJuggle: a component that turns the core Mixer into a PlayableGraph on the Animator.
// This file has only been compiled against a stand-in for Unity's API, never in a Unity editor. See the README.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ClipJuggle
{
    /// <summary>
    /// Plays, fades and blends animation clips on this object's Animator from code, without an Animator Controller.
    /// <code>
    /// var juggler = GetComponent&lt;ClipJuggler&gt;();
    /// juggler.Play(walk, 0.25f);
    /// </code>
    /// The graph advances in LateUpdate, early, at the point where Unity would normally animate.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(-10000)]
    [AddComponentMenu("Animation/Clip Juggler")]
    public sealed class ClipJuggler : MonoBehaviour, IMixerHost
    {
        [SerializeField, Tooltip("Played when the component starts. Optional.")]
        AnimationClip startClip = null;

        [SerializeField, Tooltip("Advance with unscaled time, so animation keeps going while Time.timeScale is 0.")]
        bool unscaledTime;

        [SerializeField, Tooltip("Advance by calling Step yourself instead of every LateUpdate.")]
        bool manualUpdate;

        // One slot per mixer state, at the same index as the state and as the root mixer's input port.
        sealed class Slot
        {
            public Playable top;
            public AnimationClipPlayable[] leaves;
            public ClipState[] clips;
            public float weight = -1f;
            public float[] leafWeight;
            public float[] leafSpeed;
        }

        readonly Mixer mixer = new Mixer();
        readonly Dictionary<AnimationClip, ClipState> byClip = new Dictionary<AnimationClip, ClipState>();
        readonly List<Slot> slots = new List<Slot>();
        Animator animator;
        PlayableGraph graph;
        AnimationMixerPlayable root;
        bool built;

        /// <summary>The core mixer, for anything the shortcuts here don't cover.</summary>
        public Mixer Mixer
        {
            get
            {
                Build();
                return mixer;
            }
        }

        public Animator Animator
        {
            get
            {
                Build();
                return animator;
            }
        }

        /// <summary>The graph this component made. Destroyed with the component.</summary>
        public PlayableGraph Graph
        {
            get
            {
                Build();
                return graph;
            }
        }

        public bool UnscaledTime { get => unscaledTime; set => unscaledTime = value; }
        public bool ManualUpdate { get => manualUpdate; set => manualUpdate = value; }

        /// <summary>The state for <paramref name="clip"/>, made the first time it is asked for.</summary>
        public ClipState GetState(AnimationClip clip)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            Build();
            if (byClip.TryGetValue(clip, out var state) && state.Mixer == mixer) return state;
            state = new ClipState(clip, clip.length, clip.isLooping);
            byClip[clip] = state;
            return mixer.Add(state);
        }

        /// <summary>Fades to <paramref name="clip"/> over <paramref name="fadeDuration"/> seconds. Keeps its time if it is still visible.</summary>
        public ClipState Play(AnimationClip clip, float fadeDuration = 0f) => (ClipState)Mixer.Play(GetState(clip), fadeDuration);

        /// <summary>Plays <paramref name="clip"/> from its start, fading out the pose it had if it was visible.</summary>
        public ClipState PlayFromStart(AnimationClip clip, float fadeDuration = 0f) => (ClipState)Mixer.PlayFromStart(GetState(clip), fadeDuration);

        public T Play<T>(T state, float fadeDuration = 0f) where T : AnimState => (T)Mixer.Play(state, fadeDuration);
        public T PlayFromStart<T>(T state, float fadeDuration = 0f) where T : AnimState => (T)Mixer.PlayFromStart(state, fadeDuration);

        /// <summary>Fades everything out. The character then holds its last evaluated pose.</summary>
        public void Stop(float fadeDuration = 0f) => Mixer.Stop(fadeDuration);

        /// <summary>A blend by one parameter, such as idle at 0, walk at 1.5 and run at 5 by speed. Play it like any state.</summary>
        public Blend1D CreateBlend1D(params (AnimationClip clip, float threshold)[] clips)
        {
            if (clips == null) throw new ArgumentNullException(nameof(clips));
            var states = new ClipState[clips.Length];
            var thresholds = new float[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                states[i] = NewChild(clips[i].clip);
                thresholds[i] = clips[i].threshold;
            }
            return Mixer.Add(new Blend1D(states, thresholds));
        }

        /// <summary>A blend by two parameters, with each clip at a point, such as strafe clips placed by direction.</summary>
        public Blend2D CreateBlend2D(params (AnimationClip clip, Vector2 position)[] clips)
        {
            if (clips == null) throw new ArgumentNullException(nameof(clips));
            var states = new ClipState[clips.Length];
            var xs = new float[clips.Length];
            var ys = new float[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                states[i] = NewChild(clips[i].clip);
                xs[i] = clips[i].position.x;
                ys[i] = clips[i].position.y;
            }
            return Mixer.Add(new Blend2D(states, xs, ys));
        }

        static ClipState NewChild(AnimationClip clip)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip), "A blend can't hold a missing clip.");
            return new ClipState(clip, clip.length, clip.isLooping);
        }

        /// <summary>Removes a state and its playables.</summary>
        public void Remove(AnimState state)
        {
            if (state is ClipState c && c.Clip is AnimationClip clip && byClip.TryGetValue(clip, out var known) && known == c) byClip.Remove(clip);
            Mixer.Remove(state);
        }

        void Awake() => Build();

        void Build()
        {
            if (built) return;
            built = true;
            animator = GetComponent<Animator>();
            graph = PlayableGraph.Create(name + " (ClipJuggle)");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "ClipJuggle", animator);
            root = AnimationMixerPlayable.Create(graph, 0);
            output.SetSourcePlayable(root);
            mixer.Host = this;
            if (startClip != null) Play(startClip);
        }

        void OnEnable()
        {
            Build();
            graph.Play();
        }

        void OnDisable()
        {
            if (graph.IsValid()) graph.Stop();
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            slots.Clear();
        }

        void LateUpdate()
        {
            if (!manualUpdate) Step(unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
        }

        /// <summary>Advances the mixer, copies weights, speeds and time jumps into the graph, and evaluates it.</summary>
        public void Step(float deltaTime)
        {
            Build();
            ExceptionDispatchInfo failure = null;
            try { mixer.Update(deltaTime); }
            catch (Exception e) { failure = ExceptionDispatchInfo.Capture(e); }
            // Even when a callback threw, the frame is complete in the mixer, so the pose follows it.
            Sync();
            graph.Evaluate(deltaTime);
            failure?.Throw();
        }

        void Sync()
        {
            var states = mixer.States;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var s = states[i];
                if (slot.weight != s.Weight)
                {
                    slot.weight = s.Weight;
                    root.SetInputWeight(i, s.Weight);
                }
                bool blend = s is BlendState;
                for (int j = 0; j < slot.leaves.Length; j++)
                {
                    var c = slot.clips[j];
                    var leaf = slot.leaves[j];
                    if (blend && slot.leafWeight[j] != c.Weight)
                    {
                        slot.leafWeight[j] = c.Weight;
                        slot.top.SetInputWeight(j, c.Weight);
                    }
                    if (c.TimeJumped)
                    {
                        // Setting the time twice also moves the previous time, so the jump adds no root motion.
                        leaf.SetTime(c.SyncTime);
                        leaf.SetTime(c.SyncTime);
                    }
                    if (slot.leafSpeed[j] != c.FrameSpeed)
                    {
                        slot.leafSpeed[j] = c.FrameSpeed;
                        leaf.SetSpeed(c.FrameSpeed);
                    }
                }
            }
            mixer.AfterSync();
        }

        void IMixerHost.StateAdded(AnimState state)
        {
            var slot = new Slot();
            if (state is ClipState clip)
            {
                var p = AnimationClipPlayable.Create(graph, (AnimationClip)clip.Clip);
                slot.top = p;
                slot.leaves = new[] { p };
                slot.clips = new[] { clip };
            }
            else if (state is BlendState blend)
            {
                var children = blend.Children;
                var m = AnimationMixerPlayable.Create(graph, children.Count);
                slot.top = m;
                slot.leaves = new AnimationClipPlayable[children.Count];
                slot.clips = new ClipState[children.Count];
                for (int j = 0; j < children.Count; j++)
                {
                    var p = AnimationClipPlayable.Create(graph, (AnimationClip)children[j].Clip);
                    graph.Connect(p, 0, m, j);
                    slot.leaves[j] = p;
                    slot.clips[j] = children[j];
                }
            }
            else throw new NotSupportedException("ClipJuggler can only play ClipState and BlendState.");

            slot.leafWeight = new float[slot.leaves.Length];
            slot.leafSpeed = new float[slot.leaves.Length];
            for (int j = 0; j < slot.leaves.Length; j++)
            {
                slot.leafWeight[j] = -1f;
                slot.leafSpeed[j] = float.NaN;
                var c = slot.clips[j];
                slot.leaves[j].SetTime(c.Time);
                slot.leaves[j].SetTime(c.Time);
                slot.leaves[j].SetSpeed(0);
                slot.leafSpeed[j] = 0f;
            }

            int index = state.Index;
            if (root.GetInputCount() < index + 1) root.SetInputCount(index + 1);
            graph.Connect(slot.top, 0, root, index);
            root.SetInputWeight(index, state.Weight);
            slot.weight = state.Weight;
            slots.Add(slot);
        }

        void IMixerHost.StateRemoved(AnimState state, int oldIndex, AnimState moved)
        {
            var slot = slots[oldIndex];
            root.DisconnectInput(oldIndex);
            graph.DestroySubgraph(slot.top);
            int last = slots.Count - 1;
            if (moved != null)
            {
                var movedSlot = slots[last];
                root.DisconnectInput(last);
                graph.Connect(movedSlot.top, 0, root, oldIndex);
                root.SetInputWeight(oldIndex, moved.Weight);
                movedSlot.weight = moved.Weight;
                slots[oldIndex] = movedSlot;
            }
            slots.RemoveAt(last);
            root.SetInputCount(slots.Count);
        }
    }
}
