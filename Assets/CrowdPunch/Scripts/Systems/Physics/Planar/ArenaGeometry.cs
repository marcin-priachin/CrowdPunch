using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Physics.Planar
{
    // Preserve the actual mesh, compound, convex or primitive and its filter.
    // The box only culls queries. It never supplies the contact normal.
    public struct ArenaSurface
    {
        public RigidBody Body;
        public Aabb Bounds;
        public int Index;
        public bool Enclosure;
    }

    public partial struct ArenaSolver
    {
        // Unity collider casts stop slightly short of contact. The distance pass
        // must accept that margin, or the next sweep can see the same hit at t=0.
        const float CastSkin = .002f;
        const float CacheRange = .12f;

        public static ArenaSolver Create(int count, int surfaces, Allocator allocator)
        {
            return new ArenaSolver
            {
                D = new NativeArray<Disc>(count,allocator),
                Rules = new NativeArray<ArenaContactRules>(count,allocator),
                Shapes = new NativeArray<RigidBody>(count,allocator),
                Surfaces = new NativeArray<ArenaSurface>(surfaces,allocator),
                SurfaceCount = surfaces,
                Nearby = new NativeList<DistanceHit>(16,allocator),
                Nodes = new NativeArray<LoadNode>(count,allocator),
                Heads = new NativeArray<int>(math.ceilpow2(math.max(4,count*4)),allocator),
                Pairs = new NativeList<Constraint>(count*8,allocator),
                Events = new NativeList<Constraint>(count*12,allocator)
            };
        }

        public void Dispose()
        {
            if (Falls.IsCreated) Falls.Dispose();
            D.Dispose(); Rules.Dispose(); Shapes.Dispose(); Surfaces.Dispose(); Nearby.Dispose();
            Nodes.Dispose(); Heads.Dispose(); Pairs.Dispose(); Events.Dispose();
        }

        public void SetSurface(int i, RigidBody body, int index, bool enclosure = false)
        {
            Surfaces[i] = new ArenaSurface { Body=body, Index=index, Enclosure=enclosure, Bounds=body.CalculateAabb() };
        }

        // Project only upright, centered colliders. Tilted and offset geometry
        // belongs to the 3D solver, including spheres with an off-axis center.
        public static bool TryRadius(RigidBody body, out float radius)
        {
            radius=0;
            if (!body.Collider.IsCreated || body.Scale<=0) return false;
            ref var c=ref body.Collider.Value;
            if (c.Type==ColliderType.Capsule)
            {
                var cap=UnsafeUtility.As<Collider,CapsuleCollider>(ref c).Geometry;
                if (math.lengthsq(math.rotate(body.WorldFromBody.rot,cap.Vertex0).xz)>1e-8f ||
                    math.lengthsq(math.rotate(body.WorldFromBody.rot,cap.Vertex1).xz)>1e-8f) return false;
                radius=cap.Radius*body.Scale;
            }
            else if (c.Type==ColliderType.Sphere)
            {
                var sphere=UnsafeUtility.As<Collider,SphereCollider>(ref c).Geometry;
                if (math.lengthsq(math.rotate(body.WorldFromBody.rot,sphere.Center).xz)>1e-8f) return false;
                radius=sphere.Radius*body.Scale;
            }
            return radius>.001f && math.isfinite(radius);
        }

        public void SetBody(int slot, RigidBody body, float radius, float invI, float2 velocity, float spin)
        {
            Shapes[slot] = body;
            D[slot] = new Disc { Slot=slot, InverseMass=1, Radius=radius, InverseInertia=invI,
                P=body.WorldFromBody.pos.xz, V=velocity, Spin=spin };
        }

        bool CanCollide(in Disc a, in Disc b) =>
            !Suppressed(a.Slot,b.Slot) &&
            CollisionFilter.IsCollisionEnabled(Shapes[a.Slot].Collider.Value.GetCollisionFilter(),
                Shapes[b.Slot].Collider.Value.GetCollisionFilter()) &&
            (!Falls.IsCreated || LateralPair(a, b));

        static bool Solid(Material material) =>
            material.CollisionResponse == CollisionResponsePolicy.Collide ||
            material.CollisionResponse == CollisionResponsePolicy.CollideRaiseCollisionEvents;

        struct Approach : ICollector<ColliderCastHit>
        {
            public float2 Travel;
            public quaternion Rotation;
            public float MaxFraction { get; set; }
            public int NumHits { get; private set; }
            public bool EarlyOutOnFirstHit => false;
            public bool AddHit(ColliderCastHit hit)
            {
                float3 n = math.rotate(Rotation,hit.SurfaceNormal);
                if (!Solid(hit.Material) || math.abs(n.y) >= .7f ||
                    math.dot(Travel, n.xz) >= -.000001f || hit.Fraction <= 0) return false;
                MaxFraction = math.min(MaxFraction,hit.Fraction);
                NumHits = 1;
                return true;
            }
        }

        float SweepSurfaces(Disc a,float duration)
        {
            if (a.InverseMass == 0 || IsFalling(a.Slot)) return duration;
            float2 travel = duration*a.Travel;
            if (a.Clearance > 0 && math.distancesq(a.CheckedAt,a.P+travel) < math.square(a.Clearance) &&
                math.distancesq(a.CheckedAt,a.P) < math.square(a.Clearance)) return duration;
            var body = Shapes[a.Slot];
            float3 start = body.WorldFromBody.pos;
            start.xz = a.P;
            float3 end = start;
            end.xz += travel;
            var collector = new Approach { MaxFraction=1, Travel=travel };
            float2 lo=math.min(a.P,end.xz)-a.Radius-CastSkin, hi=math.max(a.P,end.xz)+a.Radius+CastSkin;
            for (int s=0; s<SurfaceCount; s++)
            {
                var surface=Surfaces[s];
                if (surface.Enclosure && Rules[a.Slot].Launched) continue;
                if (math.any(surface.Bounds.Max.xz<lo) || math.any(surface.Bounds.Min.xz>hi)) continue;
                // Direct RigidBody queries in Unity Physics 6.6 initialize the child
                // selector to zero. A collider-local query starts at the mesh root.
                var target=surface.Body;
                var inv=math.inverse(target.WorldFromBody);
                var input=new ColliderCastInput(body.Collider,math.transform(inv,start)/target.Scale,
                    math.transform(inv,end)/target.Scale,math.mul(inv.rot,body.WorldFromBody.rot),body.Scale/target.Scale);
                collector.Rotation=target.WorldFromBody.rot;
                target.Collider.Value.CastCollider(input,ref collector);
            }
            return collector.MaxFraction*duration;
        }

        // VISION-004, COMBAT-002/003/018. Ground projection cancels vertical
        // motion, but the normal load still limits sliding and twisting. For
        // an upright, centered body the floor friction axes are independent.
        // Express the yaw impulse as momentum per unit mass, then use one
        // Coulomb limit for both components, as in Unity's contact Jacobian.
        void ApplyFloorFriction()
        {
            for (int i = 0; i < D.Length; ++i)
            {
                var a = D[i];
                if (a.FloorDrag <= 0) continue;
                float twist = a.InverseInertia > 0 ? a.Spin * a.InverseMass / a.InverseInertia : 0;
                float magnitude = math.sqrt(math.lengthsq(a.V) + twist * twist);
                if (magnitude > 0)
                {
                    float remaining = math.max(0, 1 - a.FloorDrag / magnitude);
                    a.V *= remaining;
                    if (a.InverseInertia > 0) a.Spin *= remaining;
                }
                a.FloorDrag = 0;
                D[i] = a;
            }
        }

        bool SurfaceContacts(int i, ref Disc a, bool project, float floorDt = 0)
        {
            if (IsFalling(a.Slot) || a.InverseMass == 0 && (project || Rules[a.Slot].Boss)) return false;
            if (a.Clearance>0 && math.distancesq(a.P,a.CheckedAt)<math.square(a.Clearance)) return false;
            var body=Shapes[a.Slot];
            var pose=body.WorldFromBody;
            pose.pos.xz=a.P;
            float2 lo=a.P-a.Radius-CacheRange, hi=a.P+a.Radius+CacheRange;
            float clearance=CacheRange;
            int first=Pairs.Length;
            bool pushed=false;
            for (int s=0;s<SurfaceCount;s++)
            {
                var surface=Surfaces[s];
                if (surface.Enclosure && Rules[a.Slot].Launched) continue;
                if (math.any(surface.Bounds.Max.xz<lo) || math.any(surface.Bounds.Min.xz>hi)) continue;
                Nearby.Clear();
                var target=surface.Body;
                var local=math.mul(math.inverse(target.WorldFromBody),pose);
                local.pos/=target.Scale;
                var input=new ColliderDistanceInput(body.Collider,CacheRange/target.Scale,local,body.Scale/target.Scale);
                target.Collider.Value.CalculateDistance(input,ref Nearby);
                for (int h=0;h<Nearby.Length;h++)
                {
                    var hit=Nearby[h];
                    hit.SurfaceNormal=math.rotate(target.WorldFromBody.rot,hit.SurfaceNormal);
                    hit.Position=math.transform(target.WorldFromBody,hit.Position*target.Scale);
                    float gap=hit.Distance*target.Scale;
                    if (!Solid(hit.Material)) continue;
                    if (math.abs(hit.SurfaceNormal.y) >= .7f)
                    {
                        // Only real supporting faces carry weight. Reuse this
                        // query and take one load across adjacent floor leaves.
                        if (floorDt > 0 && hit.SurfaceNormal.y > .9999f && math.abs(gap) <= CastSkin)
                        {
                            float load = Rules[a.Slot].FloorAcceleration * floorDt - math.max(0, gap) / floorDt;
                            if (load > 0)
                            {
                                var moving = AuthoritativeLaunchContactSystem.ContactMaterial(body.Collider);
                                float drag = Material.GetCombinedFriction(moving, hit.Material) * load;
                                a.FloorDrag = math.max(a.FloorDrag, drag);
                            }
                        }
                        continue;
                    }
                    clearance=math.min(clearance,gap);
                    if (gap>CastSkin) continue;
                    if (Rules[a.Slot].Dashing && math.abs(hit.SurfaceNormal.y) > DasherObstacleRedirectSystem.MaximumWallNormalY)
                        RequiresVerticalSolve = true;
                    float2 n=-math.normalizesafe(hit.SurfaceNormal.xz);
                    float plane=math.dot(pose.pos.xz,n)+gap;
                    if (project)
                    {
                        float depth=math.dot(a.P,n)-plane;
                        if (depth>.0005f) { a.P-=n*depth; pushed=true; }
                        continue;
                    }
                    if (a.InverseMass == 0)
                    {
                        // Only report a live touch. The motor owns the actual
                        // bend and its mailbox supplies the verified impulse.
                        Record(new Constraint { A=i, B=-1-s, N=n, Point=hit.Position.xz });
                        continue;
                    }
                    if (gap<-.001f) correctDepth=true;
                    float closing=math.dot(a.V,n);
                    // COMBAT-012. A secondary launch can reach several surfaces
                    // before its next transfer. Use the actual hit leaf, as the
                    // committed trajectory predictor does for the direct body.
                    var material=AuthoritativeLaunchContactSystem.ContactMaterial(body.Collider);
                    var next = new Constraint { A=i, B=-1-s, N=n, Plane=plane, Point=hit.Position.xz,
                        WallFriction=Material.GetCombinedFriction(material,hit.Material),
                        Bounce=Material.GetCombinedRestitution(material,hit.Material)*math.max(0,closing) };
                    // Adjacent triangles of a single face must not double its impulse.
                    int k=first;
                    for (;k<Pairs.Length;k++)
                    {
                        var old=Pairs[k];
                        if (math.dot(n,old.N)<.995f) continue;
                        if (gap < old.Plane-math.dot(pose.pos.xz,old.N)) Pairs[k]=next;
                        break;
                    }
                    if (k==Pairs.Length) Pairs.Add(next);
                }
            }
            a.CheckedAt=pose.pos.xz;
            a.Clearance=math.max(0,clearance-CastSkin);
            return project ? pushed : Pairs.Length>first;
        }
    }
}
