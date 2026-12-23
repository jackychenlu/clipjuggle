using System;
using System.Collections.Generic;

namespace ClipJuggle
{
    /// <summary>
    /// Several clips mixed by a parameter, such as idle, walk and run by speed. The blend's own events, speed and
    /// normalized time apply to the whole mix. With <see cref="Synchronize"/> on, every clip is stretched so that all of
    /// them reach the same point of their cycle together, which keeps feet in step.
    /// </summary>
    public abstract class BlendState : AnimState
    {
        readonly ClipState[] children;
        readonly float[] scratch;
        double normalized;

        protected BlendState(IReadOnlyList<ClipState> clips)
        {
            if (clips == null) throw new ArgumentNullException(nameof(clips));
            if (clips.Count == 0) throw new ArgumentException("A blend needs at least one clip.", nameof(clips));
            children = new ClipState[clips.Count];
            for (int i = 0; i < clips.Count; i++)
            {
                var c = clips[i] ?? throw new ArgumentException("A blend can't hold a null clip state.", nameof(clips));
                if (c.parent != null || c.mixer != null) throw new ArgumentException("Each clip state can only be in one place. Make a new ClipState for the blend.", nameof(clips));
                for (int j = 0; j < i; j++)
                    if (ReferenceEquals(children[j], c)) throw new ArgumentException("The same clip state is in the blend twice.", nameof(clips));
                c.parent = this;
                c.index = i;
                c.IsPlaying = true;
                children[i] = c;
            }
            scratch = new float[children.Length];
        }

        /// <summary>The clips in the blend, in the order given. Their <see cref="AnimState.Weight"/> is their share inside the blend.</summary>
        public IReadOnlyList<ClipState> Children => children;

        /// <summary>Stretch every clip to one shared cycle length. On by default.</summary>
        public bool Synchronize { get; set; } = true;

        public override bool IsLooping
        {
            get
            {
                foreach (var c in children) if (!c.IsLooping) return false;
                return true;
            }
        }

        /// <summary>The weighted length of the clips, which is how long one cycle of the blend takes.</summary>
        public override double Length
        {
            get
            {
                double sum = 0, total = 0, longest = 0;
                foreach (var c in children)
                {
                    sum += c.Weight * c.Length;
                    total += c.Weight;
                    if (c.Length > longest) longest = c.Length;
                }
                return total > 0 ? sum / total : longest;
            }
        }

        internal override double GetTime() => normalized * Length;
        internal override double GetNormalizedTime() => normalized;

        internal override void JumpTo(double value)
        {
            double length = Length;
            JumpToNormalized(length > 0 ? value / length : 0.0);
        }

        internal override void JumpToNormalized(double value)
        {
            normalized = value;
            jumpVersion++;
            startInclusive = true;
            foreach (var c in children) c.JumpTo(value * c.Length);
        }

        internal override void OnJump() { }

        internal override void Advance(float deltaTime, bool playing)
        {
            float rate = playing ? Speed : 0f;
            double length = Length;
            if (length > 0) normalized += (double)deltaTime * rate / length;
            foreach (var c in children)
            {
                float childRate = rate;
                if (Synchronize && length > 0 && c.Length > 0) childRate = (float)(rate * (c.Length / length));
                c.AdvanceAt(deltaTime, childRate);
            }
        }

        internal override void AfterWeights() => RefreshWeights();

        internal override void ClearJumps()
        {
            foreach (var c in children) c.ClearJumps();
        }

        /// <summary>Works out the clip weights from the parameter now. The mixer also does this after every update.</summary>
        public void RefreshWeights()
        {
            Array.Clear(scratch, 0, scratch.Length);
            ComputeWeights(scratch);
            float total = 0f;
            foreach (var w in scratch) total += w;
            for (int i = 0; i < children.Length; i++)
            {
                float w = total > 0f ? scratch[i] / total : (i == 0 ? 1f : 0f);
                children[i].Weight = w;
                children[i].TargetWeight = w;
            }
        }

        /// <summary>Writes one weight per clip into <paramref name="weights"/>. They are scaled to add up to 1 afterwards.</summary>
        protected abstract void ComputeWeights(float[] weights);
    }

    /// <summary>Clips placed on a line by threshold, mixed by one parameter. The two clips around the parameter share the weight.</summary>
    public sealed class Blend1D : BlendState
    {
        readonly float[] thresholds;
        float parameter;

        public Blend1D(IReadOnlyList<ClipState> clips, IReadOnlyList<float> thresholds) : base(clips)
        {
            if (thresholds == null) throw new ArgumentNullException(nameof(thresholds));
            if (thresholds.Count != clips.Count) throw new ArgumentException("Give one threshold per clip.", nameof(thresholds));
            this.thresholds = new float[thresholds.Count];
            for (int i = 0; i < thresholds.Count; i++)
            {
                float t = thresholds[i];
                if (float.IsNaN(t) || float.IsInfinity(t)) throw new ArgumentException("Thresholds must be finite numbers.", nameof(thresholds));
                if (i > 0 && !(t > this.thresholds[i - 1])) throw new ArgumentException("Thresholds must go up, with no two the same.", nameof(thresholds));
                this.thresholds[i] = t;
            }
            parameter = this.thresholds[0];
            RefreshWeights();
        }

        public IReadOnlyList<float> Thresholds => thresholds;

        /// <summary>The value that picks the mix, such as the character's speed. Outside the thresholds it clamps to the nearest clip.</summary>
        public float Parameter
        {
            get => parameter;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), "The parameter must be a finite number.");
                parameter = value;
            }
        }

        protected override void ComputeWeights(float[] weights)
        {
            int last = thresholds.Length - 1;
            if (parameter <= thresholds[0]) { weights[0] = 1f; return; }
            if (parameter >= thresholds[last]) { weights[last] = 1f; return; }
            for (int i = 0; i < last; i++)
            {
                float a = thresholds[i], b = thresholds[i + 1];
                if (parameter < b)
                {
                    float t = (parameter - a) / (b - a);
                    weights[i] = 1f - t;
                    weights[i + 1] = t;
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Clips placed at points on a plane, mixed by an X and Y parameter, such as a strafe set placed by move direction.
    /// Weights use gradient band interpolation (Johansen, 2009), the method behind freeform cartesian blending.
    /// </summary>
    public sealed class Blend2D : BlendState
    {
        readonly float[] xs, ys;

        public Blend2D(IReadOnlyList<ClipState> clips, IReadOnlyList<float> x, IReadOnlyList<float> y) : base(clips)
        {
            if (x == null) throw new ArgumentNullException(nameof(x));
            if (y == null) throw new ArgumentNullException(nameof(y));
            if (x.Count != clips.Count || y.Count != clips.Count) throw new ArgumentException("Give one point per clip.");
            xs = new float[x.Count];
            ys = new float[y.Count];
            for (int i = 0; i < xs.Length; i++)
            {
                xs[i] = x[i];
                ys[i] = y[i];
                if (float.IsNaN(xs[i]) || float.IsInfinity(xs[i]) || float.IsNaN(ys[i]) || float.IsInfinity(ys[i])) throw new ArgumentException("Points must be finite numbers.");
                for (int j = 0; j < i; j++)
                    if (xs[j] == xs[i] && ys[j] == ys[i]) throw new ArgumentException("Two clips are at the same point.");
            }
            RefreshWeights();
        }

        public float ParameterX { get; set; }
        public float ParameterY { get; set; }

        public float PointX(int i) => xs[i];
        public float PointY(int i) => ys[i];

        protected override void ComputeWeights(float[] weights)
        {
            int n = xs.Length;
            float px = ParameterX, py = ParameterY;
            if (float.IsNaN(px) || float.IsNaN(py) || float.IsInfinity(px) || float.IsInfinity(py)) throw new InvalidOperationException("The blend parameters must be finite numbers.");
            if (n == 1) { weights[0] = 1f; return; }
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                float best = 1f;
                float ax = px - xs[i], ay = py - ys[i];
                for (int j = 0; j < n && best > 0f; j++)
                {
                    if (j == i) continue;
                    float bx = xs[j] - xs[i], by = ys[j] - ys[i];
                    float h = 1f - (ax * bx + ay * by) / (bx * bx + by * by);
                    if (h < best) best = h;
                }
                weights[i] = best > 0f ? best : 0f;
                total += weights[i];
            }
            if (total > 0f) return;
            // Not expected with distinct points, but never leave the pose empty: give it all to the nearest clip.
            int nearest = 0;
            float nearestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float dx = px - xs[i], dy = py - ys[i], d = dx * dx + dy * dy;
                if (d < nearestDist) { nearestDist = d; nearest = i; }
            }
            weights[nearest] = 1f;
        }
    }
}
