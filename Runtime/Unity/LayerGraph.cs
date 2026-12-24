// One layer's part of the PlayableGraph: a mixer playable with a clip or a nested mixer on each input.
// This file has only been compiled against a stand-in for Unity's API, never in a Unity editor. See the README.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ClipJuggle
{
    /// <summary>Keeps the playables of one core Mixer in step with it. Used by the base layer and by every added layer.</summary>
    sealed class LayerGraph : IMixerHost
    {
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

        readonly Mixer mixer;
        readonly Dictionary<AnimationClip, ClipState> byClip = new Dictionary<AnimationClip, ClipState>();
        readonly List<Slot> slots = new List<Slot>();
        PlayableGraph graph;
        AnimationMixerPlayable root;

        internal AnimationMixerPlayable Root => root;

        internal LayerGraph(PlayableGraph graph, Mixer mixer)
        {
            this.graph = graph;
            this.mixer = mixer;
            root = AnimationMixerPlayable.Create(graph, 0);
            mixer.Host = this;
        }

        internal ClipState GetState(AnimationClip clip)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            if (byClip.TryGetValue(clip, out var state) && state.Mixer == mixer) return state;
            state = new ClipState(clip, clip.length, clip.isLooping);
            byClip[clip] = state;
            return mixer.Add(state);
        }

        internal Blend1D CreateBlend1D((AnimationClip clip, float threshold)[] clips)
        {
            if (clips == null) throw new ArgumentNullException(nameof(clips));
            var states = new ClipState[clips.Length];
            var thresholds = new float[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                states[i] = NewChild(clips[i].clip);
                thresholds[i] = clips[i].threshold;
            }
            return mixer.Add(new Blend1D(states, thresholds));
        }

        internal Blend2D CreateBlend2D((AnimationClip clip, Vector2 position)[] clips)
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
            return mixer.Add(new Blend2D(states, xs, ys));
        }

        static ClipState NewChild(AnimationClip clip)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip), "A blend can't hold a missing clip.");
            return new ClipState(clip, clip.length, clip.isLooping);
        }

        internal void Remove(AnimState state)
        {
            if (state is ClipState c && c.Clip is AnimationClip clip && byClip.TryGetValue(clip, out var known) && known == c) byClip.Remove(clip);
            mixer.Remove(state);
        }

        /// <summary>Copies weights, speeds and time jumps into the playables.</summary>
        internal void Sync()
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
