using Unity.Collections;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Physics.Planar
{
    public struct LoadNode
    {
        public int Parent, Size, Degree, Arrival;
        public bool Dense, Impact, Braced, Rear;
        public float2 Incoming, Axis;
        public float Spin, Pressure, PressureWave, Work, Square, Scale;
    }

    public partial struct ArenaSolver
    {
        public NativeArray<LoadNode> Nodes;
        // Same values for all fixtures. The 1.25 cm band is 1.25% of a diameter.
        const float Relaxation = 1.3f, Shear = .7f;
        const int Release = 4;
        const float SupportGap = .0125f;
        const float ImpactSpeed = 5;

        float Spacing(float reach) => reach - math.min(.25f * reach, math.max(0, CompressionDepth - .005f));

        // A late ricochet can leave two neighbours compressed after the final
        // velocity pass. Split only the excess displacement and keep the impulse.
        void ProjectCompression()
        {
            // A plane clamp can move the lead disc back into a pair we already
            // visited. Recheck only after substantial corrections, with a hard cap.
            for (int pass = 0; pass < 10; ++pass)
            {
                if (pass != 0) BuildGrid();
                bool repeat = false;
                for (int i = 0; i < D.Length; ++i)
                {
                    var a = D[i];
                    for (int x = -1; x <= 1; ++x)
                    for (int y = -1; y <= 1; ++y)
                    {
                        int2 cell = a.Cell + new int2(x,y);
                        for (int j = Heads[Hash(cell)]; j > i; j = D[j].Next)
                        {
                            var b = D[j];
                            float2 p = b.P - a.P;
                            float minSpacing = Spacing(a.Radius + b.Radius);
                            if (math.any(b.Cell != cell) || math.lengthsq(p) >= math.square(minSpacing) || !CanCollide(a,b)) continue;
                            float length = math.length(p);
                            float2 normal = length > 1e-7f ? p / length : new float2(1,0);
                            float ma = InverseMass(a,b), mb = InverseMass(b,a);
                            if (ma + mb == 0) continue;
                            repeat |= length < minSpacing - .005f;
                            float2 push = normal * ((minSpacing - length) / (ma + mb));
                            a.P -= ma * push;
                            b.P += mb * push;
                            D[j] = b;
                        }
                    }
                    repeat |= SurfaceContacts(i, ref a, true);
                    D[i] = a;
                }
                if (!repeat) return;
            }
        }

        int Root(int i)
        {
            while (Nodes[i].Parent != i) i = Nodes[i].Parent;
            return i;
        }

        void Join(int i, int j)
        {
            var a = Nodes[i]; a.Degree++; Nodes[i] = a;
            var b = Nodes[j]; b.Degree++; Nodes[j] = b;
            i = Root(i); j = Root(j);
            if (i == j) return;
            if (Nodes[i].Size < Nodes[j].Size) { int tmp = i; i = j; j = tmp; }
            a = Nodes[i]; b = Nodes[j];
            a.Size += b.Size; b.Parent = i;
            Nodes[i] = a; Nodes[j] = b;
        }

        bool SupportedImpact(int index)
        {
            if (index < 0 || D[index].Patch != 0) return false;
            var a = D[index];
            int neighbours = 0;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                int2 cell = a.Cell + new int2(x,y);
                for (int j = Heads[Hash(cell)]; j >= 0; j = D[j].Next)
                {
                    if (index == j || math.any(D[j].Cell != cell) || !CanCollide(a,D[j])) continue;
                    if (math.distancesq(a.P,D[j].P) <= math.square(a.Radius + D[j].Radius + SupportGap)
                        && ++neighbours >= 3) return true;
                }
            }
            return false;
        }

        // Reuse the group scratch after a purely physical batch. A wall
        // contact cannot increase the iteration count in a disconnected group.
        bool WallStack(int count)
        {
            for (int k = 0; k < count; ++k)
            {
                var p = Pairs[k];
                Nodes[p.A] = new LoadNode { Parent = p.A, Size = 1 };
                if (p.B >= 0) Nodes[p.B] = new LoadNode { Parent = p.B, Size = 1 };
            }
            for (int k = 0; k < count; ++k)
            {
                var p = Pairs[k];
                if (p.B >= 0) Join(p.A,p.B);
            }
            bool found = false;
            for (int k = 0; k < count; ++k)
            {
                var p = Pairs[k];
                if (p.B >= 0) continue;
                int id = Root(p.A);
                var a = Nodes[id];
                if (a.Size < StackSize) continue;
                found = true;
                a.Dense = true;
                Nodes[id] = a;
            }
            if (!found) return false;
            for (int k = 0; k < count; ++k)
            {
                int i = Pairs[k].A;
                var a = Nodes[i];
                a.Dense = Nodes[Root(i)].Dense;
                Nodes[i] = a;
            }
            return true;
        }

        // A fast hit can reverse into a close neighbour in the same solve.
        // Axis holds the strike normal until Load replaces it with a pressure axis.
        void StrikeAxis(int i, int j, float2 direction)
        {
            if (math.dot(D[i].V, direction) <= HardHit || math.lengthsq(D[j].V) > 4f) return;
            var node = Nodes[i];
            node.Axis = direction;
            Nodes[i] = node;
        }

        bool Backed(int i, int j, float2 toRear)
        {
            var a = Nodes[i];
            if (math.dot(a.Axis, toRear) > -RearAlignment || math.lengthsq(D[j].V) > 4f) return false;
            var b = Nodes[j];
            a.Braced = true;
            b.Rear = true;
            Nodes[i] = a;
            Nodes[j] = b;
            return true;
        }

        // COMBAT-002/003. A real fast impact may compress a connected patch of
        // almost touching neighbours. A gap alone can never initiate a response.
        bool PrepareContacts(ref int count)
        {
            if (D.Length < 4) return false;
            // The compliant patch assumes a closed, equal-mass system. A
            // driven contact supplies external work. Use physical constraints
            // alone for that batch and never bridge a gap to a motor.
            for (int k = 0; k < count; k++)
            {
                var p = Pairs[k];
                if (D[p.A].InverseMass != 1 || Rules[D[p.A].Slot].Boss ||
                    p.B >= 0 && (D[p.B].InverseMass != 1 || Rules[D[p.B].Slot].Boss)) return false;
            }
            bool hit = false;
            for (int k = 0; k < count; ++k)
                if (Pairs[k].Bounce >= Restitution * ImpactSpeed &&
                    (SupportedImpact(Pairs[k].A) || SupportedImpact(Pairs[k].B))) { hit = true; break; }
            if (!hit) return false;
            for (int i = 0; i < D.Length; ++i)
                Nodes[i] = new LoadNode { Parent = i, Arrival = int.MaxValue, Size = 1, Incoming = D[i].V, Spin = D[i].Spin };
            for (int k = 0; k < count; ++k)
            {
                var p = Pairs[k];
                if (p.B < 0) continue;
                Join(p.A,p.B);
                if (p.Bounce > HardHit * Restitution)
                {
                    StrikeAxis(p.A,p.B,p.N);
                    StrikeAxis(p.B,p.A,-p.N);
                }
            }

            // The one fast exception is separating into a strike. Its rear
            // constraint has no restitution and only pushes if the solved
            // reversal closes the gap. Head-on approaches still use CCD.
            for (int i = 0; i < D.Length; ++i)
            {
                var a = D[i];
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                {
                    int2 c = a.Cell + new int2(x, y);
                    for (int j = Heads[Hash(c)]; j > i; j = D[j].Next)
                    {
                        var b = D[j];
                        if (math.any(b.Cell != c)) continue;
                        float2 delta = b.P - a.P;
                        float d2 = math.lengthsq(delta);
                        float reach = a.Radius + b.Radius;
                        if (d2 > math.square(reach + SupportGap) || d2 <= math.square(reach + Skin) || !CanCollide(a,b)) continue;
                        if (a.InverseMass != 1 || b.InverseMass != 1 || Rules[a.Slot].Boss || Rules[b.Slot].Boss) continue;
                        float dist = math.sqrt(d2);
                        float2 n = delta / dist;
                        float closing = math.dot(a.V - b.V,n);
                        if (math.abs(closing) > 2f &&
                            !(closing < -HardHit && (Backed(i,j,n) || Backed(j,i,-n)))) continue;
                        Join(i,j);
                        Pairs.Add(new Constraint { A = i, B = j, N = n,
                            Bounce = -math.max(closing,(dist - reach) / Dt) });
                    }
                }
            }

            for (int i = 0; i < D.Length; ++i)
            {
                var body = Nodes[i];
                body.Parent = Root(i);
                Nodes[i] = body;
                if (body.Degree < 3) continue;
                var root = Nodes[body.Parent]; root.Dense = true; Nodes[body.Parent] = root;
            }
            bool any = false;
            for (int k = 0; k < count; ++k)
            {
                var p = Pairs[k];
                bool boundary = p.B < 0 && Nodes[p.A].Degree > 0 && SupportedImpact(p.A);
                if (p.Bounce < Restitution * ImpactSpeed || !(SupportedImpact(p.A) || SupportedImpact(p.B))) continue;
                int id = Nodes[p.A].Parent;
                var root = Nodes[id];
                root.PressureWave = math.max(root.PressureWave,p.Bounce/Restitution);
                if (!root.Dense && !boundary) continue;
                root.Impact = true;
                root.Braced |= Nodes[p.A].Braced || (p.B >= 0 && Nodes[p.B].Braced);
                Nodes[id] = root;
                any = true;
            }
            int kept = count;
            if (any)
            {
                for (int k = 0; k < Pairs.Length; ++k)
                {
                    var p = Pairs[k];
                    if (!Nodes[Nodes[p.A].Parent].Impact) continue;
                    if (k >= count) Pairs[kept++] = p;
                    else
                    {
                        // Loaded contacts return some compression to the striker.
                        // Coupling both sides of the striker changes its effective
                        // mass. Use the higher target before the island energy cap.
                        if (p.B < 0) p.Bounce *= 1.2f;
                        else if (p.Bounce > 30)
                        {
                            var group = Nodes[Nodes[p.A].Parent];
                            p.Bounce = group.Braced ? RecoilTarget(p.Bounce,group.PressureWave) : p.Bounce * 1.1f;
                        }
                        Pairs[k] = p;
                    }
                }
            }
            Pairs.ResizeUninitialized(kept);
            count = kept;
            return any;
        }

        // A newly compressed support can drive its neighbours on the next
        // pass. This bounds propagation independently of pair traversal order.
        void Mark(int i,int pass)
        {
            if (i < 0) return;
            var a = Nodes[i];
            if (a.Arrival <= pass) return;
            a.Arrival = pass;
            Nodes[i] = a;
        }

        void Load(int i, Constraint p)
        {
            if (i < 0) return;
            var body = Nodes[i];
            if (body.Degree < 3 || p.J <= body.Pressure) return;
            body.Axis = p.N; body.Pressure = p.J;
            Nodes[i] = body;
        }

        float Lateral(int i, float2 normal)
        {
            var body = Nodes[i];
            float across = 1 - math.square(math.dot(body.Axis,normal));
            return body.Pressure * math.square(across);
        }

        // Treat loaded bodies as slightly compliant. Release part of their
        // compression across the load axis, only through supported contacts.
        void SpreadCompression(int count)
        {
            for (int k = 0; k < count; ++k)
            {
                var p = Pairs[k];
                Load(p.A,p); Load(p.B,p);
            }
            for (int k = 0; k < count; ++k)
            {
                var p = Pairs[k];
                if (!Nodes[Nodes[p.A].Parent].Impact) continue;
                if (p.B < 0)
                {
                    // A stationary front body can transmit a load from behind.
                    // Reflect part of that pressure, then apply the island energy cap.
                    p.Bounce = math.max(p.Bounce, math.min(12f, WallLoad * p.J));
                    Pairs[k] = p;
                    continue;
                }
                float pressure = math.max(Lateral(p.A,p.N), Lateral(p.B,p.N));
                float speed = Transverse * pressure;
                if (p.Bounce < 0) speed += p.Bounce;
                if (speed > 0)
                {
                    p.Bounce = math.max(speed,p.Bounce);
                    // Model the extra grip of a body pinned by the surrounding group.
                    p.Support = Shear * pressure;
                    Pairs[k] = p;
                }
            }
        }

        // K(v + t*dv) - K(v) = t*work + t*t*square (twice kinetic energy).
        // One scale per connected island preserves equal and opposite impulses.
        void LimitEnergy()
        {
            for (int i = 0; i < D.Length; ++i)
            {
                var a = Nodes[i]; var root = Nodes[a.Parent];
                if (!root.Impact) continue;
                var d = D[i];
                d.Patch = a.Parent + 1;
                // The first impulse is immediate. Later layers shorten travel,
                // without delaying events or altering the exported momentum.
                if (!a.Rear && a.Arrival < int.MaxValue && math.lengthsq(a.Incoming) <= 4 && timeLeft > 1e-6f)
                {
                    float delay = root.Braced
                        ? math.lerp(BracedHop,.00025f,YieldFraction(root.PressureWave))
                        : TimePerHop;
                    d.Ramp = (d.V - a.Incoming) * math.min(.95f,(a.Arrival-1) * delay/timeLeft);
                }
                D[i] = d;
                float2 dv = D[i].V - a.Incoming;
                float dw = D[i].Spin - a.Spin;
                root.Work += 2 * (math.dot(a.Incoming,dv) + a.Spin * dw / math.max(1e-6f,D[i].InverseInertia));
                root.Square += math.lengthsq(dv) + dw * dw / math.max(1e-6f,D[i].InverseInertia);
                Nodes[a.Parent] = root;
            }
            bool clamp = false;
            for (int i = 0; i < D.Length; ++i)
            {
                var a = Nodes[i];
                if (!a.Impact) continue;
                a.Scale = a.Work + a.Square > 0 ? math.saturate(-a.Work / math.max(a.Square,1e-20f)) : 1;
                clamp |= a.Scale < 1;
                Nodes[i] = a;
            }
            if (!clamp) return;
            for (int k = 0; k < Pairs.Length; ++k)
            {
                var p = Pairs[k];
                var root = Nodes[Nodes[p.A].Parent];
                if (!root.Impact) continue;
                p.J *= root.Scale; p.TangentJ *= root.Scale;
                Pairs[k] = p;
            }
            for (int i = 0; i < D.Length; ++i)
            {
                var a = Nodes[i]; var root = Nodes[a.Parent];
                if (!root.Impact || root.Scale == 1) continue;
                var d = D[i];
                d.V = math.lerp(a.Incoming,d.V,root.Scale); d.Ramp *= root.Scale;
                d.Spin = math.lerp(a.Spin,d.Spin,root.Scale);
                D[i] = d;
            }
        }
    }
}
