// A small stand-in for the parts of Unity that ClipJuggler.cs uses, so it can be compiled and run without Unity.
//
// Every public member carries a "ref:" note with the declaration it copies from Unity's C# reference source
// (github.com/Unity-Technologies/UnityCsReference). Tools~/check-unity-api.mjs checks that each note is found in
// every Unity version the package claims to support. The behaviour (how time moves, how weights multiply) is this
// file's own simple model, written for the tests. It is not Unity's code and proves nothing about Unity's engine.
using System;
using System.Collections.Generic;

#pragma warning disable CS0649, CS0414

namespace UnityEngine
{
    public partial class Object // ref: public partial class Object
    {
        public string name { get; set; } = "GameObject"; // ref: public string name
        // Only the samples use this, and they are compiled, never run.
        public static T Instantiate<T>(T original) where T : UnityEngine.Object => throw new NotSupportedException(); // ref: public static T Instantiate<T>(T original) where T : UnityEngine.Object
    }

    public partial class Debug // ref: public partial class Debug
    {
        public static void Log(object message) => Console.WriteLine(message); // ref: public static void Log(object message)
    }

    public partial class Component : Object // ref: public partial class Component : UnityEngine.Object
    {
        internal List<Component> siblings;
        public T GetComponent<T>() // ref: public unsafe T GetComponent<T>()
        {
            foreach (var c in siblings) if (c is T t) return t;
            return default;
        }
    }

    public class Behaviour : Component { } // ref: public class Behaviour : Component
    public class MonoBehaviour : Behaviour { } // ref: public class MonoBehaviour : Behaviour
    public partial class Animator : Behaviour { } // ref: public partial class Animator : Behaviour
    public sealed partial class AvatarMask : Object { } // ref: public sealed partial class AvatarMask : Object
    public partial class Motion : Object { } // ref: public partial class Motion : Object

    public sealed class AnimationClip : Motion // ref: public sealed class AnimationClip : Motion
    {
        internal float lengthValue;
        internal bool loopingValue;
        public float length => lengthValue; // ref: public extern float length { get; }
        public bool isLooping => loopingValue; // ref: extern public bool isLooping
    }

    public struct Vector2 // ref: struct Vector2 : IEquatable<Vector2>, IFormattable
    {
        public float x; // ref: public float x;
        public float y; // ref: public float y;
        public Vector2(float x, float y) { this.x = x; this.y = y; } // ref: public Vector2(float x, float y)
    }

    public class Time // ref: public class Time
    {
        internal static float delta, unscaledDelta;
        public static float deltaTime => delta; // ref: public static extern float deltaTime { get; }
        public static float unscaledDeltaTime => unscaledDelta; // ref: public static extern float unscaledDeltaTime { get; }
    }

    public sealed class DisallowMultipleComponent : Attribute { } // ref: public sealed class DisallowMultipleComponent : Attribute {}
    public sealed class RequireComponent : Attribute // ref: public sealed class RequireComponent : Attribute
    {
        public RequireComponent(Type requiredComponent) { } // ref: public RequireComponent(Type requiredComponent)
    }
    public class DefaultExecutionOrder : Attribute // ref: public class DefaultExecutionOrder : Attribute
    {
        public DefaultExecutionOrder(int order) { } // ref: public DefaultExecutionOrder(int order)
    }
    public sealed class AddComponentMenu : Attribute // ref: public sealed class AddComponentMenu : Attribute
    {
        public AddComponentMenu(string menuName) { } // ref: public AddComponentMenu(string menuName)
    }
    public sealed partial class SerializeField : Attribute { } // ref: public sealed partial class SerializeField : Attribute
    public abstract class PropertyAttribute : Attribute { } // ref: public abstract class PropertyAttribute : Attribute
    public class TooltipAttribute : PropertyAttribute // ref: public class TooltipAttribute : PropertyAttribute
    {
        public TooltipAttribute(string tooltip) { } // ref: public TooltipAttribute(string tooltip)
    }
}

namespace UnityEngine.Playables
{
    public enum DirectorUpdateMode // ref: public enum DirectorUpdateMode
    {
        DSPClock = 0,
        GameTime = 1,
        UnscaledGameTime = 2,
        Manual = 3, // ref: Manual = 3
    }

    // The simulation: a node per playable.
    internal sealed class Node
    {
        internal readonly Sim sim;
        internal readonly int id;
        internal readonly AnimationClip clip;
        internal readonly List<Node> inputs = new List<Node>();
        internal readonly List<float> weights = new List<float>();
        internal double time, previousTime, speed = 1;
        internal int setTimeCalls, setSpeedCalls, setWeightCalls;
        internal bool destroyed;
        internal readonly Dictionary<uint, AvatarMask> masks = new Dictionary<uint, AvatarMask>();
        internal readonly HashSet<uint> additive = new HashSet<uint>();
        internal Node(Sim sim, int id, AnimationClip clip) { this.sim = sim; this.id = id; this.clip = clip; }
        internal void Check() { if (destroyed) throw new InvalidOperationException("The playable was destroyed."); }
    }

    internal sealed class Sim
    {
        internal readonly List<Node> nodes = new List<Node>();
        internal Node outputSource;
        internal DirectorUpdateMode mode = DirectorUpdateMode.GameTime;
        internal bool valid = true, playing;
        internal int evaluations;
        internal readonly Dictionary<AnimationClip, (double weight, double time)> pose = new Dictionary<AnimationClip, (double, double)>();
        internal readonly List<(Node node, double weight)> leaves = new List<(Node, double)>();

        internal Node NewNode(AnimationClip clip)
        {
            var n = new Node(this, nodes.Count, clip);
            nodes.Add(n);
            return n;
        }

        // Time moves by deltaTime times the product of the speeds down the path, then the pose is mixed by the
        // product of the weights. A playable reached twice would advance twice, as nothing here shares nodes.
        internal void Evaluate(float dt)
        {
            if (!valid) throw new InvalidOperationException("The graph was destroyed.");
            evaluations++;
            pose.Clear();
            leaves.Clear();
            if (outputSource != null) Visit(outputSource, dt, 1.0, 1.0);
        }

        void Visit(Node n, float dt, double speed, double weight)
        {
            n.Check();
            double s = speed * n.speed;
            n.previousTime = n.time;
            n.time += dt * s;
            if (n.clip != null)
            {
                leaves.Add((n, weight));
                if (weight > 0) pose[n.clip] = pose.TryGetValue(n.clip, out var p) ? (p.weight + weight, n.time) : (weight, n.time);
            }
            for (int i = 0; i < n.inputs.Count; i++)
                if (n.inputs[i] != null) Visit(n.inputs[i], dt, s, weight * n.weights[i]);
        }
    }

    public struct PlayableHandle // ref: public struct PlayableHandle : IEquatable<PlayableHandle>
    {
        internal Node node;
    }

    public interface IPlayable // ref: public interface IPlayable
    {
        PlayableHandle GetHandle(); // ref: PlayableHandle GetHandle();
    }

    public struct Playable : IPlayable, IEquatable<Playable> // ref: public struct Playable : IPlayable, IEquatable<Playable>
    {
        internal PlayableHandle handle;
        public PlayableHandle GetHandle() => handle; // ref: public PlayableHandle GetHandle()
        public bool Equals(Playable other) => handle.node == other.handle.node; // ref: public bool Equals(Playable other)
    }

    public interface IPlayableOutput { } // ref: public interface IPlayableOutput

    public struct PlayableGraph // ref: public struct PlayableGraph
    {
        internal Sim sim;
        public static PlayableGraph Create(string name) => new PlayableGraph { sim = new Sim() }; // ref: extern public static PlayableGraph Create(string name);
        public void Destroy() { sim.valid = false; foreach (var n in sim.nodes) n.destroyed = true; } // ref: extern public void Destroy();
        public bool IsValid() => sim != null && sim.valid; // ref: extern public bool IsValid();
        public void Play() => sim.playing = true; // ref: extern public void Play();
        public void Stop() => sim.playing = false; // ref: extern public void Stop();
        public void Evaluate(float deltaTime) => sim.Evaluate(deltaTime); // ref: extern public void Evaluate([DefaultValue("0")] float deltaTime);
        public void SetTimeUpdateMode(DirectorUpdateMode value) => sim.mode = value; // ref: extern public void SetTimeUpdateMode(DirectorUpdateMode value);

        public bool Connect<U, V>(U source, int sourceOutputPort, V destination, int destinationInputPort) // ref: public bool Connect<U, V>(U source, int sourceOutputPort, V destination, int destinationInputPort)
            where U : struct, IPlayable
            where V : struct, IPlayable
        {
            var src = source.GetHandle().node;
            var dst = destination.GetHandle().node;
            src.Check(); dst.Check();
            if (sourceOutputPort != 0) throw new ArgumentOutOfRangeException(nameof(sourceOutputPort));
            if (destinationInputPort < 0 || destinationInputPort >= dst.inputs.Count) throw new ArgumentOutOfRangeException(nameof(destinationInputPort), "The input port doesn't exist.");
            if (dst.inputs[destinationInputPort] != null) throw new InvalidOperationException("The input port is already connected.");
            foreach (var n in sim.nodes) if (n.inputs.Contains(src)) throw new InvalidOperationException("The source is already connected.");
            dst.inputs[destinationInputPort] = src;
            return true;
        }

        public void DestroySubgraph<U>(U playable) // ref: public void DestroySubgraph<U>(U playable)
            where U : struct, IPlayable
        {
            var top = playable.GetHandle().node;
            foreach (var o in sim.nodes) for (int i = 0; i < o.inputs.Count; i++) if (o.inputs[i] == top) throw new InvalidOperationException("Disconnect the playable before destroying it.");
            Mark(top);
        }

        static void Mark(Node n)
        {
            n.Check();
            n.destroyed = true;
            foreach (var c in n.inputs) if (c != null) Mark(c);
        }
    }

    public static class PlayableExtensions // ref: public static class PlayableExtensions
    {
        static Node N<U>(U p) where U : struct, IPlayable { var n = p.GetHandle().node; n.Check(); return n; }

        public static void SetSpeed<U>(this U playable, double value) where U : struct, IPlayable { var n = N(playable); n.speed = value; n.setSpeedCalls++; } // ref: public static void SetSpeed<U>(this U playable, double value)
        public static void SetTime<U>(this U playable, double value) where U : struct, IPlayable { var n = N(playable); n.previousTime = n.time; n.time = value; n.setTimeCalls++; } // ref: public static void SetTime<U>(this U playable, double value)
        public static void SetInputCount<U>(this U playable, int value) where U : struct, IPlayable // ref: public static void SetInputCount<U>(this U playable, int value)
        {
            var n = N(playable);
            while (n.inputs.Count > value)
            {
                if (n.inputs[n.inputs.Count - 1] != null) throw new InvalidOperationException("The model only shrinks over empty ports.");
                n.inputs.RemoveAt(n.inputs.Count - 1); n.weights.RemoveAt(n.weights.Count - 1);
            }
            while (n.inputs.Count < value) { n.inputs.Add(null); n.weights.Add(0f); }
        }
        public static int GetInputCount<U>(this U playable) where U : struct, IPlayable => N(playable).inputs.Count; // ref: public static int GetInputCount<U>(this U playable)
        public static void SetInputWeight<U>(this U playable, int inputIndex, float weight) where U : struct, IPlayable // ref: public static void SetInputWeight<U>(this U playable, int inputIndex, float weight)
        {
            var n = N(playable);
            if (inputIndex < 0 || inputIndex >= n.weights.Count) throw new ArgumentOutOfRangeException(nameof(inputIndex));
            n.weights[inputIndex] = weight;
            n.setWeightCalls++;
        }
        public static void DisconnectInput<U>(this U playable, int inputPort) where U : struct, IPlayable // ref: public static void DisconnectInput<U>(this U playable, int inputPort)
        {
            var n = N(playable);
            n.inputs[inputPort] = null;
            n.weights[inputPort] = 0f;
        }
    }

    public static partial class PlayableOutputExtensions // ref: public static partial class PlayableOutputExtensions
    {
        public static void SetSourcePlayable<U, V>(this U output, V value) // ref: public static void SetSourcePlayable<U, V>(this U output, V value)
            where U : struct, IPlayableOutput
            where V : struct, IPlayable
        {
            var n = value.GetHandle().node;
            n.sim.outputSource = n;
        }
    }
}

namespace UnityEngine.Animations
{
    using UnityEngine.Playables;

    public struct AnimationPlayableOutput : IPlayableOutput // ref: public struct AnimationPlayableOutput : IPlayableOutput
    {
        internal Animator target;
        public static AnimationPlayableOutput Create(PlayableGraph graph, string name, Animator target) => new AnimationPlayableOutput { target = target }; // ref: public static AnimationPlayableOutput Create(PlayableGraph graph, string name, Animator target)
    }

    public struct AnimationMixerPlayable : IPlayable, IEquatable<AnimationMixerPlayable> // ref: public struct AnimationMixerPlayable : IPlayable, IEquatable<AnimationMixerPlayable>
    {
        internal PlayableHandle handle;
        public static AnimationMixerPlayable Create(PlayableGraph graph, int inputCount = 0) // ref: public static AnimationMixerPlayable Create(PlayableGraph graph, int inputCount = 0)
        {
            var p = new AnimationMixerPlayable { handle = new PlayableHandle { node = graph.sim.NewNode(null) } };
            p.SetInputCount(inputCount);
            return p;
        }
        public PlayableHandle GetHandle() => handle; // ref: public PlayableHandle GetHandle()
        public static implicit operator Playable(AnimationMixerPlayable playable) => new Playable { handle = playable.handle }; // ref: public static implicit operator Playable(AnimationMixerPlayable playable)
        public bool Equals(AnimationMixerPlayable other) => handle.node == other.handle.node; // ref: public bool Equals(AnimationMixerPlayable other)
    }

    // The model multiplies weights only: it doesn't know that a layer covers the ones below it, or what a mask does.
    public struct AnimationLayerMixerPlayable : IPlayable, IEquatable<AnimationLayerMixerPlayable> // ref: public struct AnimationLayerMixerPlayable : IPlayable, IEquatable<AnimationLayerMixerPlayable>
    {
        internal PlayableHandle handle;
        public static AnimationLayerMixerPlayable Create(PlayableGraph graph, int inputCount = 0) // ref: public static AnimationLayerMixerPlayable Create(PlayableGraph graph, int inputCount = 0)
        {
            var p = new AnimationLayerMixerPlayable { handle = new PlayableHandle { node = graph.sim.NewNode(null) } };
            p.SetInputCount(inputCount);
            return p;
        }
        public PlayableHandle GetHandle() => handle; // ref: public PlayableHandle GetHandle()
        public static implicit operator Playable(AnimationLayerMixerPlayable playable) => new Playable { handle = playable.handle }; // ref: public static implicit operator Playable(AnimationLayerMixerPlayable playable)
        public bool Equals(AnimationLayerMixerPlayable other) => handle.node == other.handle.node; // ref: public bool Equals(AnimationLayerMixerPlayable other)

        public void SetLayerAdditive(uint layerIndex, bool value) // ref: public void SetLayerAdditive(uint layerIndex, bool value)
        {
            Check(layerIndex);
            if (value) handle.node.additive.Add(layerIndex); else handle.node.additive.Remove(layerIndex);
        }

        public void SetLayerMaskFromAvatarMask(uint layerIndex, AvatarMask mask) // ref: public void SetLayerMaskFromAvatarMask(uint layerIndex, AvatarMask mask)
        {
            Check(layerIndex);
            handle.node.masks[layerIndex] = mask ?? throw new ArgumentNullException(nameof(mask));
        }

        void Check(uint layerIndex) { if (layerIndex >= handle.node.inputs.Count) throw new ArgumentOutOfRangeException(nameof(layerIndex)); }
    }

    public struct AnimationClipPlayable : IPlayable, IEquatable<AnimationClipPlayable> // ref: public struct AnimationClipPlayable : IPlayable, IEquatable<AnimationClipPlayable>
    {
        internal PlayableHandle handle;
        public static AnimationClipPlayable Create(PlayableGraph graph, AnimationClip clip) // ref: public static AnimationClipPlayable Create(PlayableGraph graph, AnimationClip clip)
            => new AnimationClipPlayable { handle = new PlayableHandle { node = graph.sim.NewNode(clip ?? throw new ArgumentNullException(nameof(clip))) } };
        public PlayableHandle GetHandle() => handle; // ref: public PlayableHandle GetHandle()
        public static implicit operator Playable(AnimationClipPlayable playable) => new Playable { handle = playable.handle }; // ref: public static implicit operator Playable(AnimationClipPlayable playable)
        public bool Equals(AnimationClipPlayable other) => handle.node == other.handle.node; // ref: public bool Equals(AnimationClipPlayable other)
    }
}
