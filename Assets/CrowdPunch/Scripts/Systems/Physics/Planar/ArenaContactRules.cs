using CrowdPunch.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Physics.Planar
{
    // Indexed by the original input slot, independent of geometric sorting.
    public struct ArenaContactRules
    {
        public Entity PartnerRecord;
        public bool Arcade, Launched, Motor, Dashing, CanReceive, NinjaPass, NormalTier, Segment, Boss, Dino;
        public SnakeSegment Snake;
        public Entity CrowdSurface;
        public float2 Incoming, CrowdIncoming, InitialVelocity;
        public float GameplayInverseMass;
        public float FloorAcceleration;
    }

    public partial struct ArenaSolver
    {
        public NativeArray<ArenaContactRules> Rules;
        public float GravityMagnitude;

        // LINK-002, NINJA-003, SNAKE-001. Every query (including support
        // contacts and overlap projection) must use the same pair filter.
        bool Suppressed(int i, int j)
        {
            var a = Rules[i];
            var b = Rules[j];
            if (a.PartnerRecord != Entity.Null && a.PartnerRecord == b.PartnerRecord &&
                (a.Launched || b.Launched)) return true;
            if (a.NinjaPass && b.NormalTier && !b.Launched ||
                b.NinjaPass && a.NormalTier && !a.Launched) return true;
            return Excludes(a, b, Shapes[j].Entity) || Excludes(b, a, Shapes[i].Entity);
        }

        static bool Excludes(in ArenaContactRules a, in ArenaContactRules b, Entity other)
        {
            if (!a.Segment) return false;
            if (other == a.Snake.Head) return a.Snake.Detached == 0 || a.Snake.BouncedOutsideOwner == 0;
            return b.Segment && SnakeContactSystem.Excludes(a.Snake, b.Snake);
        }

        // PLAYER-003. The motor owns its transform, including all live
        // obstacle checks. Only a physical disc contact can load a victim.
        float MotorSeparation(int i, int j, float2 normal, float restitution)
        {
            var path = Rules[i];
            var victim = Rules[j];
            if (!path.Motor || !victim.CanReceive) return 0;
            var incoming = path.CrowdSurface == Shapes[j].Entity ? path.CrowdIncoming : path.Incoming;
            float closing = math.dot(incoming - victim.InitialVelocity, normal);
            if (closing <= 0) return 0;
            return AuthoritativeLaunchContactSystem.RequiredSeparation(closing, restitution,
                path.GameplayInverseMass, victim.GameplayInverseMass,
                math.dot(victim.InitialVelocity - path.InitialVelocity, normal));
        }

        // PLAYER-003, COMBAT-002/003/012. A committed source cannot recoil.
        // For a verified, unobstructed hit, include its victim in the initial
        // constraint pass so the outgoing velocity has a full tick of travel,
        // as in Unity's solve-before-integration path. Keep ordinary CCD for
        // uncertain paths, protected targets and already touching bodies.
        void GatherMotorHits()
        {
            for (int i = 0; i < D.Length; ++i)
            {
                var a = D[i];
                if (!Rules[a.Slot].Motor) continue;
                for (int j = 0; j < D.Length; ++j)
                {
                    var b = D[j];
                    if (!Rules[b.Slot].CanReceive || b.InverseMass <= 0) continue;
                    float2 delta = b.P - a.P, relative = b.V - a.V;
                    float closing = -math.dot(delta, relative);
                    float reach = a.Radius + b.Radius;
                    if (closing <= 0 || math.lengthsq(delta) <= math.square(reach + Skin)) continue;
                    float entry = EntryTime(delta, relative, reach, closing);
                    if (entry == float.MaxValue) continue;
                    if (entry > Dt)
                    {
                        if (math.lengthsq(delta + Dt * relative) > math.square(reach + Skin)) continue;
                        entry = Dt;
                    }
                    if (!CanCollide(a,b) || EarlierContact(i, j, entry)) continue;

                    float distance = math.length(delta);
                    float2 normal = delta / distance;
                    float restitution = ContactRestitution(a.Slot, b.Slot);
                    float drive = DrivenSeparation(-math.dot(relative, normal), distance - reach, restitution);
                    float transfer = MotorSeparation(a.Slot, b.Slot, normal, restitution);
                    float2 atHit = (delta + entry * relative) / reach;
                    Pairs.Add(new Constraint
                    {
                        A = i, B = j, N = normal, Bounce = math.max(drive, transfer),
                        Point = a.P + entry * a.V + a.Radius * atHit, SweptMotor = true
                    });
                }
            }
        }

        // Match Unity Physics' contact-distance and restitution targets before
        // the authoritative Jacobian takes their maximum with the mass-based
        // transfer. The world gravity term affects restitution even on a
        // grounded body. It does not add vertical velocity to that body.
        float DrivenSeparation(float closing, float gap, float restitution)
        {
            float approach = gap * math.rcp(Dt);
            float rest = GravityMagnitude * Dt;
            if (closing <= approach || closing <= rest || restitution <= 0) return -approach;
            float rebound = (closing - rest) * restitution;
            return math.sqrt(math.max(0, rebound * rebound - 2 * GravityMagnitude * gap));
        }

        // Test the victim's original motion, including slow discs below the
        // usual CCD threshold. The motor already owns its obstacle sweep.
        bool EarlierContact(int source, int victim, float entry)
        {
            var b = D[victim];
            foreach (var pair in Pairs)
                if (pair.A == victim && pair.B < 0 && math.dot(b.V, pair.N) > 0) return true;
            if (math.lengthsq(b.V) > 0 && SweepSurfaces(b, entry) < entry) return true;
            for (int k = 0; k < D.Length; ++k)
            {
                if (k == source || k == victim) continue;
                var other = D[k];
                float2 delta = other.P - b.P, relative = other.V - b.V;
                float closing = -math.dot(delta, relative);
                if (closing <= 0) continue;
                float reach = b.Radius + other.Radius;
                if ((math.lengthsq(delta) <= math.square(reach + Skin) ||
                    EntryTime(delta, relative, reach, closing) < entry) && CanCollide(b,other)) return true;
            }
            return false;
        }

        // Dino's mass factors apply only against launched bodies. A motor
        // touching a resistant body leaves interpretation to its live sweep.
        float InverseMass(in Disc a, in Disc b)
            => Rules[a.Slot].Dino && Rules[b.Slot].Launched ? 0f : a.InverseMass;

        float ContactRestitution(int i, int j)
            => Material.GetCombinedRestitution(AuthoritativeLaunchContactSystem.ContactMaterial(Shapes[i].Collider),
                AuthoritativeLaunchContactSystem.ContactMaterial(Shapes[j].Collider));
    }
}
