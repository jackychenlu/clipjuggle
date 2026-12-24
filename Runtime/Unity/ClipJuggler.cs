// The Unity side of ClipJuggle: a component that turns the core mixers into a PlayableGraph on the Animator.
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
    public sealed class ClipJuggler : MonoBehaviour
    {
        [SerializeField, Tooltip("Played when the component starts. Optional.")]
        AnimationClip startClip = null;

        [SerializeField, Tooltip("Advance with unscaled time, so animation keeps going while Time.timeScale is 0.")]
        bool unscaledTime;

        [SerializeField, Tooltip("Advance by calling Step yourself instead of every LateUpdate.")]
        bool manualUpdate;

        readonly List<JuggleLayer> layers = new List<JuggleLayer>();
        Mixer mixer;
        LayerGraph body;
        Animator animator;
        PlayableGraph graph;
        AnimationPlayableOutput output;
        AnimationLayerMixerPlayable layerMixer;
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
            Build();
            return body.GetState(clip);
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
            Build();
            return body.CreateBlend1D(clips);
        }

        /// <summary>A blend by two parameters, with each clip at a point, such as strafe clips placed by direction.</summary>
        public Blend2D CreateBlend2D(params (AnimationClip clip, Vector2 position)[] clips)
        {
            Build();
            return body.CreateBlend2D(clips);
        }

        /// <summary>The layers added with <see cref="AddLayer"/>, bottom to top. The base layer isn't in this list.</summary>
        public IReadOnlyList<JuggleLayer> Layers => layers;

        /// <summary>
        /// Adds a layer on top of everything played so far. What plays on it replaces the pose below, only on the parts
        /// <paramref name="mask"/> turns on, or everywhere without a mask. With <paramref name="additive"/> it is added to
        /// the pose below instead; the clips then need an additive reference pose in their import settings.
        /// A layer stays until this component is destroyed.
        /// </summary>
        public JuggleLayer AddLayer(AvatarMask mask = null, bool additive = false)
        {
            Build();
            int port = layers.Count + 1;
            if (port == 1)
            {
                // Without layers the base mixer drives the output directly.
                layerMixer = AnimationLayerMixerPlayable.Create(graph, 2);
                output.SetSourcePlayable(layerMixer);
                graph.Connect(body.Root, 0, layerMixer, 0);
                layerMixer.SetInputWeight(0, 1f);
            }
            else layerMixer.SetInputCount(port + 1);
            var layer = new JuggleLayer(graph, mask, additive);
            graph.Connect(layer.Body.Root, 0, layerMixer, port);
            layerMixer.SetInputWeight(port, 0f);
            layerMixer.SetLayerAdditive((uint)port, additive);
            if (mask != null) layerMixer.SetLayerMaskFromAvatarMask((uint)port, mask);
            layers.Add(layer);
            return layer;
        }

        /// <summary>Removes a state of the base layer and its playables.</summary>
        public void Remove(AnimState state)
        {
            Build();
            body.Remove(state);
        }

        void Awake() => Build();

        void Build()
        {
            if (built) return;
            built = true;
            animator = GetComponent<Animator>();
            graph = PlayableGraph.Create(name + " (ClipJuggle)");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "ClipJuggle", animator);
            mixer = new Mixer();
            body = new LayerGraph(graph, mixer);
            output.SetSourcePlayable(body.Root);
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
            // A layer added by a callback starts next frame.
            int count = layers.Count;
            try { mixer.Update(deltaTime); }
            catch (Exception e) { failure = ExceptionDispatchInfo.Capture(e); }
            for (int i = 0; i < count; i++)
            {
                try { layers[i].Core.Update(deltaTime); }
                catch (Exception e) { if (failure == null) failure = ExceptionDispatchInfo.Capture(e); }
            }
            // Even when a callback threw, the frame is complete in the mixers, so the pose follows them.
            body.Sync();
            for (int i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];
                layer.Body.Sync();
                if (layer.sentWeight != layer.Weight)
                {
                    layer.sentWeight = layer.Weight;
                    layerMixer.SetInputWeight(i + 1, layer.Weight);
                }
            }
            graph.Evaluate(deltaTime);
            failure?.Throw();
        }
    }
}
