using System;
using System.Collections.Generic;

namespace ClipJuggle
{
    /// <summary>
    /// Callbacks at points of a state's normalized time (0 is the start, 1 the end of one pass), plus <see cref="OnEnd"/>.
    /// An event fires in the frame its time is passed, in time order, once per pass of a looping clip.
    /// By default only the state being faded in or played fires events; a state that is fading out stays quiet.
    /// </summary>
    public sealed class EventList
    {
        struct Entry
        {
            public double Time;
            public Action Callback;
        }

        readonly AnimState owner;
        readonly List<Entry> entries = new List<Entry>(4);
        internal int version;

        internal EventList(AnimState owner) => this.owner = owner;

        /// <summary>Called each time the state passes its end: once for a clip that doesn't loop, once per loop otherwise.
        /// For a state playing backwards, the end is time 0.</summary>
        public Action OnEnd { get; set; }

        /// <summary>Let this state fire events while it fades out. Off by default, so an old footstep doesn't fire after you switch.</summary>
        public bool FireWhileFadingOut { get; set; }

        public int Count => entries.Count;

        public double TimeAt(int i) => entries[i].Time;
        public Action CallbackAt(int i) => entries[i].Callback;

        /// <summary>Adds a callback at a normalized time from 0 to 1. Several callbacks may share a time; they run in the order added.</summary>
        public void Add(double normalizedTime, Action callback)
        {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            if (!(normalizedTime >= 0.0 && normalizedTime <= 1.0)) throw new ArgumentOutOfRangeException(nameof(normalizedTime), "Event times are normalized, from 0 to 1.");
            int at = entries.Count;
            while (at > 0 && entries[at - 1].Time > normalizedTime) at--;
            entries.Insert(at, new Entry { Time = normalizedTime, Callback = callback });
            version++;
        }

        /// <summary>Removes every entry with this callback. Returns how many were removed.</summary>
        public int Remove(Action callback)
        {
            int removed = entries.RemoveAll(e => e.Callback == callback);
            if (removed > 0) version++;
            return removed;
        }

        public void RemoveAt(int i)
        {
            entries.RemoveAt(i);
            version++;
        }

        /// <summary>Removes the timed callbacks and <see cref="OnEnd"/>.</summary>
        public void Clear()
        {
            entries.Clear();
            OnEnd = null;
            version++;
        }

        internal bool Empty => entries.Count == 0 && OnEnd == null;

        /// <summary>Most passes reported in one frame when a short loop runs many times in one long frame.</summary>
        internal const int MaxPassesPerFrame = 16;

        // Fires what lies between from and to (normalized). Returns false when a callback changed the state or the
        // list, which stops the rest of this frame's events for this state.
        internal bool Fire(double from, double to, bool includeFrom, bool looping, Mixer mixer)
        {
            if (to == from && !includeFrom) return true;
            int jump = owner.jumpVersion;
            int ver = version;
            if (to >= from)
            {
                long first = looping ? (long)Math.Floor(from) : 0;
                long last = looping ? (long)Math.Floor(to) : 0;
                if (last - first > MaxPassesPerFrame) first = last - MaxPassesPerFrame;
                for (long k = first; k <= last; k++)
                {
                    for (int i = 0; i < entries.Count; i++)
                    {
                        double x = k + entries[i].Time;
                        if (In(x, from, to, includeFrom) && !Call(entries[i].Callback, jump, ver, mixer)) return false;
                    }
                    if (In(k + 1, from, to, includeFrom) && OnEnd != null && !Call(OnEnd, jump, ver, mixer)) return false;
                }
            }
            else
            {
                long first = looping ? (long)Math.Ceiling(from) - 1 : 0;
                long last = looping ? (long)Math.Ceiling(to) - 1 : 0;
                if (first - last > MaxPassesPerFrame) first = last + MaxPassesPerFrame;
                for (long k = first; k >= last; k--)
                {
                    for (int i = entries.Count - 1; i >= 0; i--)
                    {
                        double x = k + entries[i].Time;
                        if (InBack(x, from, to, includeFrom) && !Call(entries[i].Callback, jump, ver, mixer)) return false;
                    }
                    if (InBack(k, from, to, includeFrom) && OnEnd != null && !Call(OnEnd, jump, ver, mixer)) return false;
                }
            }
            return true;
        }

        static bool In(double x, double from, double to, bool includeFrom) => (includeFrom ? x >= from : x > from) && x <= to;
        static bool InBack(double x, double from, double to, bool includeFrom) => (includeFrom ? x <= from : x < from) && x >= to;

        bool Call(Action callback, int jump, int ver, Mixer mixer)
        {
            mixer.Invoke(callback);
            return owner.jumpVersion == jump && version == ver && owner.mixer == mixer && mixer.CanFire(owner);
        }
    }
}
