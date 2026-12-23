// A character with idle, walk and run blended by speed, and an attack that hits partway and then returns to moving.
// Put it next to a ClipJuggler, assign the clips, and call SetSpeed and Attack from your own movement and input code.
// This sample has been compiled against a stand-in for Unity, never run in Unity.
using ClipJuggle;
using UnityEngine;

namespace ClipJuggle.Samples
{
    [RequireComponent(typeof(ClipJuggler))]
    public sealed class HeroAnimation : MonoBehaviour
    {
        [SerializeField] AnimationClip idle = null;
        [SerializeField] AnimationClip walk = null;
        [SerializeField] AnimationClip run = null;
        [SerializeField] AnimationClip attack = null;
        [SerializeField, Tooltip("Speed at which the walk clip looks right, in metres per second.")] float walkSpeed = 1.5f;
        [SerializeField, Tooltip("Speed at which the run clip looks right, in metres per second.")] float runSpeed = 5f;

        ClipJuggler juggler;
        Blend1D move;
        ClipState swing;

        void Awake()
        {
            juggler = GetComponent<ClipJuggler>();
            move = juggler.CreateBlend1D((idle, 0f), (walk, walkSpeed), (run, runSpeed));
            swing = juggler.GetState(attack);
            swing.Events.Add(0.4, Hit);
            swing.Events.OnEnd = () => juggler.Play(move, 0.25f);
            juggler.Play(move);
        }

        /// <summary>Call every frame with the character's ground speed.</summary>
        public void SetSpeed(float metresPerSecond) => move.Parameter = metresPerSecond;

        /// <summary>Starts the attack, from the beginning even if it is already playing.</summary>
        public void Attack() => juggler.PlayFromStart(swing, 0.1f);

        void Hit() => Debug.Log(name + " hits");
    }
}
