using CrowdPunch.Components;
using CrowdPunch.Systems.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Combat
{
    public static class TrackObjectHitResolution
    {
        // One isolated event. Systems collecting a physics step use Collect/Resolve
        // so a simultaneous group is never clamped one entity at a time.
        public static bool TryHit(EntityManager em, Entity target, Entity source, uint sequence,
            float3 direction, bool explosion, double now, float3 contact, uint punch = 0)
        {
            using var batch = new NativeList<Impact>(Allocator.Temp);
            Collect(em, batch, target, source, sequence, direction, explosion, contact, punch);
            return Resolve(em, batch, now);
        }

        // TRACK-003. Sweeps at distinct times are sequential. Within one entry time
        // or one blast wave, cancel opposites before discarding endpoint overflow.
        internal struct Impact : System.IComparable<Impact>
        {
            public Entity Target, Source;
            public uint Sequence, Punch;
            public float3 Contact, Normal, RelativeIncoming;
            public int Step;
            public float Fraction;
            public bool Explosion, Feedback;

            public int CompareTo(Impact other)
            {
                int order = Target.CompareTo(other.Target);
                if (order != 0) return order;
                order = Fraction.CompareTo(other.Fraction);
                if (order != 0) return order;
                order = other.Punch.CompareTo(Punch);
                if (order != 0) return order;
                order = ImpactPriority.ComparePosition(Contact, other.Contact);
                return order != 0 ? order : Source.CompareTo(other.Source);
            }
        }

        internal static void Collect(EntityManager em, NativeList<Impact> batch, Entity target,
            Entity source, uint sequence, float3 direction, bool explosion, float3 contact,
            uint punch, float fraction = 0, float3 normal = default, float3 relativeIncoming = default)
        {
            if (!FinaleHitResolution.Allows(em, target, source)) return;
            var track = em.GetComponentData<TrackObject>(target);
            var state = em.GetComponentData<TrackObjectState>(target);
            if (state.Locked != 0) return;
            var launch = em.HasComponent<EnemyLaunchState>(source) ? em.GetComponentData<EnemyLaunchState>(source) : default;
            if (!explosion && (launch.Phase != EnemyLaunchPhase.Launched
                || track.PlayerBodiesOnly != 0 && launch.Owner != EnemyLaunchOwner.Player)) return;
            if (explosion && track.PlayerBodiesOnly != 0 && track.FilterLaunchedExplosions != 0
                && launch.Phase == EnemyLaunchPhase.Launched && launch.Owner != EnemyLaunchOwner.Player) return;
            var history = em.GetBuffer<BarricadeHitHistory>(target);
            foreach (var hit in history)
                if (hit.Source == source && hit.LaunchSequence == sequence) return;
            var path = em.HasBuffer<TrackPathPoint>(target) ? em.GetBuffer<TrackPathPoint>(target, true) : default;
            int step = TrackPathGeometry.SignedStep(track, path, state.Distance, direction);
            // The body and its own blast share a launch receipt.
            for (int i = 0; i < batch.Length; ++i)
            {
                var old = batch[i];
                if (old.Target != target || old.Source != source || old.Sequence != sequence) continue;
                if (old.Fraction < fraction || old.Fraction == fraction && (!old.Explosion || explosion)) return;
                batch.RemoveAtSwapBack(i);
                break;
            }
            batch.Add(new Impact { Target = target, Source = source, Step = step, Sequence = sequence,
                Explosion = explosion, Punch = punch, Contact = contact, Fraction = fraction,
                Normal = normal, RelativeIncoming = relativeIncoming, Feedback = math.any(normal != 0) });
        }

        internal static bool Resolve(EntityManager em, NativeList<Impact> batch, double now)
        {
            if (batch.Length > 1) batch.AsArray().Sort();
            bool moved = false;
            for (int i = 0; i < batch.Length;)
            {
                var first = batch[i];
                Entity target = first.Target;
                int end = i, net = 0;
                while (end < batch.Length && batch[end].Target == target && batch[end].Fraction == first.Fraction)
                    net += batch[end++].Step;
                var track = em.GetComponentData<TrackObject>(target);
                var state = em.GetComponentData<TrackObjectState>(target);
                var history = em.GetBuffer<BarricadeHitHistory>(target);
                int next = math.clamp(state.TargetStep + net, 0, track.RequiredNetHits);
                int remaining = next - state.TargetStep;
                int step = state.TargetStep;
                for (; i < end; i++)
                {
                    var hit = batch[i];
                    bool counted = remaining * hit.Step > 0;
                    if (counted || track.ConsumeNonMovingHits != 0)
                        history.Add(new BarricadeHitHistory { Source = hit.Source, LaunchSequence = hit.Sequence });
                    if (hit.Feedback)
                        ImpactFeedbackRecording.RecordObjectContact(em, hit.Source,
                            em.GetComponentData<EnemyLaunchState>(hit.Source), hit.Contact, hit.Normal,
                            hit.RelativeIncoming, now, confirmedHit: counted);
                    if (!counted) continue;
                    remaining -= hit.Step;
                    step += hit.Step;
                    state.PushPunch = hit.Punch;
                    if (hit.Step > 0 && em.HasBuffer<TrackStepCredit>(target))
                    {
                        var credits = em.GetBuffer<TrackStepCredit>(target);
                        while (credits.Length < step) credits.Add(default);
                        credits[step - 1] = new TrackStepCredit { PunchSequence = hit.Punch };
                    }
                    var wall = em.GetComponentData<Barricade>(target);
                    wall.HitSequence++; wall.LastHitTime = now; wall.LastHitPosition = hit.Contact;
                    wall.LastHitWasBody = (byte)(!hit.Explosion && em.HasComponent<EnemyImpactFeedback>(hit.Source) ? 1 : 0);
                    em.SetComponentData(target, wall);
                }
                if (next == state.TargetStep) continue;
                if (next < state.TargetStep)
                    AchievementRecording.Record(em, new AchievementSignal { Event = AchievementEvent.CargoReversed });
                if (state.Moving == 0) em.GetBuffer<TrackPushHistory>(target).Clear();
                TrackObjectMotion.Retarget(track, ref state, next);
                em.SetComponentData(target, state);
                moved = true;
            }
            return moved;
        }
    }
}
