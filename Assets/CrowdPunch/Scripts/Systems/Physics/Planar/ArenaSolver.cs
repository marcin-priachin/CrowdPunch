using Unity.Collections;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Physics.Planar
{
    // VISION-004, COMBAT-002/003/018. Unit mass, upright, indexed by input slot.
    public struct Disc : System.IComparable<Disc>
    {
        public float Radius, InverseInertia, InverseMass;
        public float2 CheckedAt;
        public float Clearance, FloorDrag;
        public int Slot;
        public int CompareTo(Disc other)
        {
            int k = P.x.CompareTo(other.P.x);
            if (k == 0) k = P.y.CompareTo(other.P.y);
            if (k == 0) k = V.x.CompareTo(other.V.x);
            if (k == 0) k = V.y.CompareTo(other.V.y);
            if (k == 0) k = Spin.CompareTo(other.Spin);
            if (k == 0) k = Radius.CompareTo(other.Radius);
            return k;
        }
        public float2 P, V;
        public float Spin;
        public int2 Cell;
        public int Next;
        public int Patch;
        public float Turn;
        // A newly loaded support moves for only part of its first interval.
        // Store the difference between outgoing and interval-average velocity.
        public float2 Ramp;
        public float2 Travel => V - Ramp;
    }

    public struct Constraint
    {
        public int A, B; // negative B denotes a static arena plane
        public float2 N;
        public float Bounce, J, TangentJ, Support, Plane, WallFriction;
        public float2 Point;
        public bool SweptMotor;
    }

    public struct PlanarStats
    {
        public int Sweeps, Batches, Fallbacks, Contacts;
    }

    public partial struct ArenaSolver
    {
        public NativeArray<Disc> D;
        public NativeArray<RigidBody> Shapes;
        public NativeArray<ArenaSurface> Surfaces;
        internal int SurfaceCount;
        public NativeList<DistanceHit> Nearby;
        public float MaxRadius;
        public NativeArray<int> Heads;
        public NativeList<Constraint> Pairs;
        public NativeList<Constraint> Events;
        public PlanarStats Stats => stats;
        public float Dt;
        public const float Friction = .05f, Restitution = .75f;
        float gridWidth;
        float fastDistance;
        // V4 parameters are shared by every layout and orientation.
        const float HardHit = 40f, RearAlignment = .98f;
        // A compressed group stiffens over one to 1.5 diameters of travel
        // per reference interval, then yields. Do not amplify extreme speeds.
        const float LoadSpeed = 60f;
        const float BracedHop = .00075f, BracedRelaxation = 1.34f;
        static float YieldFraction(float approach) =>
            math.saturate((approach - 1.5f * LoadSpeed) / (.5f * LoadSpeed));

        static float RecoilTarget(float incoming, float approach)
        {
            float load = math.saturate((approach - LoadSpeed) / (.5f * LoadSpeed));
            float gain = 1f + .30f * load;
            return incoming * math.lerp(gain, 1.1f, YieldFraction(approach));
        }
        // Thresholds count only connected bodies. Nearby supports form
        // larger groups than the subset currently in physical contact.
        const int StackSize = 32, SupportSize = 64, StackIterations = 24;
        // V3 and V4. Bound compliant travel by closing speed as well as distance.
        // An 8 ms interval cannot absorb as much compression as a 16 ms interval.
        // Isolated pairs keep their exact entry times.
        const float MaxCompressionSpeed = 15f, TimePerHop = .005f;
        float CompressionDepth => math.min(.25f, MaxCompressionSpeed * Dt);
        const float Transverse = .063f, WallLoad = .32f;
        float timeLeft;

        const float Skin = .00002f;

        const int EventLimit = 24;
        // A pressure wave can leave additional fast boundary contacts after the
        // eight constraint passes. Only an activated patch earns this reserve.
        const int CompressionReserve = 8;
        int batchLimit;
        PlanarStats stats;

        public void Solve()
        {
            stats = default;
            RequiresVerticalSolve = false;
            if (Falls.IsCreated) PrepareHeights();
            MaxRadius = 0;
            fastDistance = .25f;
            for (int i = 0; i < D.Length; ++i)
            {
                MaxRadius = math.max(MaxRadius, D[i].Radius);
                fastDistance = math.min(fastDistance, .5f * D[i].Radius);
            }
            gridWidth = 2 * MaxRadius + SupportGap;

            // Keep a full contact pass under 1/60 s for a crowd even when
            // the caller requests a coarse tick. Export one combined event list.
            int slices = D.Length >= 4 ? math.clamp((int)math.ceil(Dt * 60 - 1e-5f),1,4) : 1;
            float outerDt = Dt;
            Dt /= slices;
            Events.Clear();
            for (int part = 0; part < slices; ++part)
            {
                if (part != 0)
                    for (int i = 0; i < D.Length; ++i)
                    {
                        var body = D[i];
                        body.Patch = 0;
                        body.Ramp = 0;
                        body.Turn += body.Spin * Dt;
                        D[i] = body;
                    }
                Advance(part == 0 ? outerDt : 0);
            }

            for (int i = 0; i < D.Length; ++i)
            {
                Disc d = D[i];
                d.Turn += d.Spin * Dt;
                D[i] = d;
            }
            Dt = outerDt;
        }

        bool correctDepth;

        void Advance(float floorDt)
        {
            batchLimit = EventLimit;
            correctDepth = false;
            // Match the production solver's geometric ordering before batching.
            D.Sort();

            // Initial simultaneous overlaps are physical contacts, never negative hit times.
            int firstBatch = stats.Batches;
            float left = Dt;
            timeLeft = Dt;
            BuildGrid();
            SolveTouching(true, floorDt);
            // Support is an external impulse. Spend it once per fixed step,
            // after the initial contact pass and before moving any body.
            if (floorDt > 0 && GravityMagnitude > 0) ApplyFloorFriction();
            while (left > 1e-7f)
            {
                float toi = Earliest(left);
                if (toi >= left) break;
                if (stats.Batches - firstBatch >= batchLimit)
                {
                    // Bounded escape for pathological chains. Count budget exhaustion explicitly.
                    ++stats.Fallbacks;
                    int slices = math.clamp((int)math.ceil(MaxSpeed() * left / .18f), 1, 24);
                    for (int n = 0; n < slices; ++n) MoveAndSolve(left / slices);
                    left = 0;
                    break;
                }
                ++stats.Batches;
                float travel = math.min(left, math.max(1e-7f, toi));
                MoveAndSolve(travel);
                left -= travel;
            }
            if (left > 0) MoveAndSolve(left);
            if (correctDepth) ProjectCompression();
        }

        int2 Cell(float2 p) => (int2)math.floor(p / gridWidth);
        int Hash(int2 c) => (int)(math.hash(c) & (uint)(Heads.Length - 1));

        void BuildGrid()
        {
            for (int i = 0; i < Heads.Length; i++) Heads[i] = -1;
            for (int i = 0; i < D.Length; ++i)
            {
                Disc b = D[i];
                b.Cell = Cell(b.P);
                int h = Hash(b.Cell);
                b.Next = Heads[h];
                D[i] = b;
                Heads[h] = i;
            }
        }

        void MoveAndSolve(float t)
        {
            timeLeft = math.max(0, timeLeft - t);
            for (int i = 0; i < D.Length; i++)
            {
                var a = D[i];
                if (IsFalling(a.Slot)) CheckAirspace(a, t);
                a.P += a.Travel * t;
                D[i] = a;
            }
            BuildGrid();
            SolveTouching();
        }

        float MaxSpeed()
        {
            float maxSq = 0;
            for (int i = 0; i < D.Length; i++) maxSq = math.max(maxSq, math.lengthsq(D[i].Travel));
            return math.sqrt(maxSq);
        }

        // Fast discs sweep against both slow and fast neighbors. Expand by the maximum
        // possible target travel, then solve the relative circle entry time exactly.
        float Earliest(float remaining)
        {
            float maxTravel = MaxSpeed() * remaining;
            if (maxTravel < fastDistance) return remaining;
            float best = remaining;
            float limitSq = math.square(fastDistance / remaining);
            for (int i = 0; i < D.Length; i++)
            {
                var a = D[i];
                if (math.lengthsq(a.Travel) < limitSq) continue;
                best = SweepSurfaces(a,best);
                float2 end = a.P + a.Travel * best;
                int2 lo = Cell(math.min(a.P, end) - (a.Radius + MaxRadius + maxTravel));
                int2 hi = Cell(math.max(a.P, end) + (a.Radius + MaxRadius + maxTravel));
                for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                {
                    var c = new int2(x, y);
                    for (int j = Heads[Hash(c)]; j >= 0; j = D[j].Next)
                    {
                        var b = D[j];
                        if (j == i || math.any(b.Cell != c) || (j < i && math.lengthsq(b.Travel) >= limitSq)) continue;
                        if (!CanCollide(a,b)) continue;
                        ++stats.Sweeps;
                        float reach = a.Radius + b.Radius;
                        float2 p = b.P - a.P, v = b.Travel - a.Travel;
                        float closing = -math.dot(p, v);
                        if (closing <= 0 || math.lengthsq(p) <= math.square(reach + Skin)) continue;
                        if (a.Patch != 0 && b.Patch == a.Patch && math.lengthsq(p) <= math.square(reach + SupportGap))
                        {
                            // Already resolved as part of this tick's compression. Leave only
                            // shallow residual closure to the end of the step. An exiting
                            // path is still swept and checked at closest approach.
                            float2 endDelta = p + remaining * v;
                            if (math.dot(endDelta,v) <= 0 && math.lengthsq(endDelta) >= math.square(reach - CompressionDepth)) continue;
                        }
                        best = math.min(best, EntryTime(p, v, reach, closing));
                    }
                }
            }
            return best;
        }

        // Call only for approaching, separated pairs. The rationalized root is
        // stable at tiny gaps. Ignore sub-micrometre grazes near tangency.
        static float EntryTime(float2 delta, float2 relative, float reach, float closing)
        {
            float speedSq = math.lengthsq(relative);
            float gap = math.lengthsq(delta) - reach * reach;
            float det = closing * closing - speedSq * gap;
            return det <= 2e-6f * speedSq ? float.MaxValue : gap / (closing + math.sqrt(det));
        }

        void SolveTouching(bool initial = false, float floorDt = 0)
        {
            bool wallContact = false;
            Pairs.Clear();
            for (int i = 0; i < D.Length; ++i)
            {
                var a = D[i];
                wallContact |= SurfaceContacts(i, ref a, false, floorDt);
                D[i] = a;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                {
                    int2 c = a.Cell + new int2(x, y);
                    for (int j = Heads[Hash(c)]; j > i; j = D[j].Next)
                    {
                        var b = D[j];
                        if (math.any(b.Cell != c)) continue;
                        float2 delta = b.P - a.P;
                        float reach = a.Radius + b.Radius;
                        if (math.lengthsq(delta) > math.square(reach + Skin) || !CanCollide(a,b)) continue;
                        if (InverseMass(a,b) + InverseMass(b,a) == 0)
                        {
                            // Even two driven bodies can trigger WIZARD-005 or
                            // boss interception. Never displace either body.
                            Record(new Constraint { A=i, B=j, N=math.normalizesafe(delta, new float2(1,0)) });
                            continue;
                        }
                        if (math.lengthsq(delta) < math.square(Spacing(reach))) correctDepth = true;
                        // No second response to a shallow compression in this interval.
                        // A deeper trajectory still needs the swept impact.
                        if (a.Patch != 0 && a.Patch == b.Patch &&
                            math.lengthsq(delta) > math.square(reach - CompressionDepth) &&
                            math.dot(b.V-a.V,delta) > -CompressionDepth/Dt)
                        {
                            float2 rel = b.Travel-a.Travel;
                            float at = math.clamp(-math.dot(delta,rel) / math.max(math.lengthsq(rel),1e-10f),0,timeLeft);
                            if (math.lengthsq(delta + at*rel) >= math.square(reach - CompressionDepth)) continue;
                        }
                        Add(i, j, math.normalizesafe(delta, new float2(1, 0)));
                    }
                }
            }
            if (initial) GatherMotorHits();
            int count = Pairs.Length;
            if (count == 0) return;
            int physicalCount = count;
            bool dense = PrepareContacts(ref count);
            stats.Contacts += count;
            // All restitution targets use the batch's incoming motion. Alternate sweep
            // direction so one side of a fork isn't always the last constraint solved.
            int passes = count == 1 ? 1 : 8;
            float stackBudget = math.saturate(120 * Dt - 1);
            bool extra = !dense && wallContact && stackBudget > 0 &&
                count >= StackSize && WallStack(count);
            // Once the fast compression phase ends, a long wall stack can
            // still be carrying load. Converge just its physical constraints.
            int iterations = extra ? passes + 2 * (int)math.round(.5f * (StackIterations - passes) * stackBudget) : passes;
            for (int pass = 0; pass < iterations; pass++)
            {
                if (dense && pass == Release) SpreadCompression(count);
                for (int k = 0; k < count; k++)
                {
                    int index = (pass & 1) == 0 ? k : count - k - 1;
                    var pair = Pairs[index];
                    int last = extra && Nodes[pair.A].Dense ? iterations : passes;
                    if (pass >= last) continue;
                    int stage = pass;
                    if (dense && index >= physicalCount)
                    {
                        var group = Nodes[Nodes[pair.A].Parent];
                        float speed = group.PressureWave;
                        // Limit propagation by the remaining fraction of the interval.
                        // Ordinary pressure travels with time. Hard hits retain their spatial budget.
                        float interval = group.Size >= SupportSize && speed < HardHit ? math.max(Dt, 1f/60) : Dt;
                        int limit = (int)math.ceil((2 + 5 * math.saturate(speed / 75)) * timeLeft / interval);
                        stage = math.min(pass,limit-1);
                    }
                    if (dense && index >= physicalCount && Nodes[pair.A].Arrival > stage && Nodes[pair.B].Arrival > stage)
                        continue;
                    var a = D[pair.A];
                    bool wall = pair.B < 0;
                    var b = wall ? default : D[pair.B];
                    float2 normal = pair.N;
                    float2 tangent = new float2(-normal.y, normal.x);
                    float2 relative = b.V - a.V;
                    float ma = wall ? a.InverseMass : InverseMass(a,b);
                    float mb = wall ? 0 : InverseMass(b,a);
                    float inverseCount = 1f / (ma + mb);
                    float relax = 1f;
                    if (dense)
                    {
                        var root = Nodes[Nodes[pair.A].Parent];
                        if (root.Impact)
                        {
                            relax = root.Braced
                                ? math.lerp(BracedRelaxation, 1.38f, YieldFraction(root.PressureWave))
                                : Relaxation;
                            // Shorter steps revisit slow, sustained loads more often.
                            if (root.Size >= SupportSize && root.PressureWave < HardHit)
                                relax *= math.clamp(Dt * 60, .5f, 1f);
                        }
                    }
                    float nextJ = math.max(0, pair.J + (pair.Bounce - math.dot(relative, normal)) * inverseCount * relax);
                    if (dense && nextJ > 0)
                    {
                        Mark(pair.A,pass + 1);
                        Mark(pair.B,pass + 1);
                    }
                    float slip = math.dot(relative, tangent) + a.Radius * a.Spin + b.Radius * b.Spin;
                    // The surrounding patch can sustain shear only on a loaded contact.
                    float friction = Rules[a.Slot].Arcade || !wall && Rules[b.Slot].Arcade
                        ? 0f : wall ? pair.WallFriction : Friction;
                    float maxJ = nextJ > 0 && !Rules[a.Slot].Boss && (wall || !Rules[b.Slot].Boss)
                        ? math.max(nextJ,pair.Support) * friction : 0;
                    float tangentMass = 1f / (ma + mb +
                        a.Radius * a.Radius * a.InverseInertia + b.Radius * b.Radius * b.InverseInertia);
                    float nextT = math.clamp(pair.TangentJ - slip * tangentMass, -maxJ, maxJ);
                    float2 impulse = (nextJ - pair.J) * normal + (nextT - pair.TangentJ) * tangent;
                    float torque = nextT - pair.TangentJ;
                    if (nextJ > 0) { a.Ramp = 0; b.Ramp = 0; }
                    a.V -= ma * impulse;
                    a.Spin += torque * a.Radius * a.InverseInertia;
                    if (!wall) { b.V += mb * impulse; b.Spin += torque * b.Radius * b.InverseInertia; }
                    pair.J = nextJ;
                    pair.TangentJ = nextT;
                    Pairs[index] = pair;
                    if (pass + 1 == last)
                    {
                        if (!dense) Record(pair);
                        // Penetration correction has no restitution and creates no momentum.
                        float gap = wall ? pair.Plane - math.dot(normal, a.P)
                            : math.dot(b.P - a.P, normal) - a.Radius - b.Radius;
                        float2 correction = normal * (inverseCount * .65f * math.max(0, -gap - .0001f));
                        a.P -= ma * correction;
                        if (!wall) b.P += mb * correction;
                    }
                    D[pair.A] = a;
                    if (!wall) D[pair.B] = b;
                }
            }
            if (dense)
            {
                batchLimit = EventLimit + CompressionReserve;
                LimitEnergy();
                for (int k = count - 1; k >= 0; --k)
                {
                    var pair = Pairs[k];
                    if (k < physicalCount || pair.J > 0) Record(pair);
                }
            }
            // Corrections can move a disc into another cell.
            BuildGrid();
        }

        void Record(Constraint pair)
        {
            if (pair.B >= 0 && !pair.SweptMotor) pair.Point = D[pair.A].P + D[pair.A].Radius * pair.N;
            pair.A = D[pair.A].Slot;
            if (pair.B >= 0) pair.B = D[pair.B].Slot;
            Events.Add(pair);
        }

        void Add(int a, int b, float2 normal)
        {
            int i = D[a].Slot, j = D[b].Slot;
            float closing = math.dot(D[a].V - D[b].V, normal);
            bool motor = Rules[i].Motor || Rules[j].Motor;
            float restitution = motor || Rules[i].Boss || Rules[j].Boss || Rules[i].Segment || Rules[j].Segment ? ContactRestitution(i,j) : Restitution;
            float bounce = restitution * math.max(0, closing);
            if (motor)
                bounce = math.max(bounce, math.max(MotorSeparation(i,j,normal,restitution),
                    MotorSeparation(j,i,-normal,restitution)));
            Pairs.Add(new Constraint { A = a, B = b, N = normal, Bounce = bounce });
        }
    }
}
