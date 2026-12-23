// Spawns many copies of a character that has a ClipJuggler, plays random clips with fades on each, and logs how long
// stepping all of them takes. The time includes Unity's own graph evaluation, since each graph is evaluated
// in ClipJuggler.Step. Use a development build or the profiler for anything you rely on.
// This sample has been compiled against a stand-in for Unity, never run in Unity, so it has produced no numbers yet.
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using ClipJuggle;
using UnityEngine;

namespace ClipJuggle.Samples
{
    public sealed class ClipJugglePerf : MonoBehaviour
    {
        [SerializeField, Tooltip("A character with an Animator and a ClipJuggler.")] ClipJuggler prefab = null;
        [SerializeField] AnimationClip[] clips = null;
        [SerializeField] int count = 500;
        [SerializeField, Tooltip("Frames to average over before each log line.")] int frames = 300;

        readonly List<ClipJuggler> crowd = new List<ClipJuggler>();
        readonly Stopwatch watch = new Stopwatch();
        readonly System.Random random = new System.Random(1);
        int measured;

        void Start()
        {
            for (int i = 0; i < count; i++)
            {
                var c = Object.Instantiate(prefab);
                c.ManualUpdate = true;
                c.Play(clips[random.Next(clips.Length)]);
                crowd.Add(c);
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            foreach (var c in crowd)
                if (random.Next(60) == 0) c.Play(clips[random.Next(clips.Length)], 0.25f);
            watch.Start();
            foreach (var c in crowd) c.Step(dt);
            watch.Stop();
            if (++measured < frames) return;
            Debug.Log($"ClipJuggle: {crowd.Count} characters, {watch.Elapsed.TotalMilliseconds / measured:F3} ms per frame on average over {measured} frames");
            watch.Reset();
            measured = 0;
        }
    }
}
