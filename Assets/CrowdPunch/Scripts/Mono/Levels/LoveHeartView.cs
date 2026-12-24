using CrowdPunch.Components;
using UnityEngine;

namespace CrowdPunch.Mono.Levels
{
    /// <summary>Scene-local animated character and world-space particle trail for HEART-001.</summary>
    public sealed class LoveHeartView : MonoBehaviour
    {
        public Animator model;
        public Material heartParticles;
        internal static LoveHeartView Active { get; private set; }

        private static readonly Color32 Red = new(255, 24, 53, 255);
        private static readonly Color32 Pink = new(255, 154, 193, 255);
        // Fly Forward In Place pitches the face down by 31 degrees on average.
        // Cancel that bias at the model center, keeping the authored bob and wingbeats.
        private const float FlightPitch = 31f;
        private const float EscapeLean = 7f;
        private const float FlightBlendSeconds = .15f;
        private static readonly int Spawn = Animator.StringToHash("Base Layer.Spawn");
        private static readonly int Fly = Animator.StringToHash("Base Layer.Fly");
        private ParticleSystem hearts, courier;
        private LoveHeartPhase previous;
        private float escapeBlend, nextHeart, nextPulse, flightBlend = 1f;

        private void OnEnable() => Active = this;
        private void OnDisable()
        {
            if (Active == this) Active = null;
        }

        private void Awake()
        {
            model.gameObject.SetActive(false);
            hearts = Particles("Rising hearts");
            courier = Particles("Healing heart", true);
        }

        private ParticleSystem Particles(string label, bool local = false)
        {
            var root = new GameObject(label);
            root.transform.SetParent(transform, false);
            var ps = root.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.maxParticles = local ? 1 : 96;
            main.startSpeed = 0;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = !local;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = heartParticles;
            ps.Play();
            return ps;
        }

        private static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, Color32 color, float size, float life)
        {
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startColor = color, startSize = size, startLifetime = life
            }, 1);
        }

        private void Pulse(Vector3 position, Color32 color, float speed)
        {
            for (int i = 0; i < 6; i++)
            {
                var radial = Quaternion.Euler(0, 60f * i, 0) * Vector3.forward;
                Emit(hearts, position + radial * .6f, radial * speed + Vector3.up * 1.4f, color, .64f, .52f);
            }
        }

        internal void Hide()
        {
            model.gameObject.SetActive(false);
            courier.Clear();
        }

        internal void ResetEntrance()
        {
            if (previous == LoveHeartPhase.Waiting) return;
            Hide();
            hearts.Clear();
            previous = LoveHeartPhase.Waiting;
            escapeBlend = nextHeart = nextPulse = 0f;
        }

        internal void Present(in LoveHeart heart, Vector3 particle, Vector3 player)
        {
            Vector3 center = heart.Position;
            if (heart.Phase == LoveHeartPhase.Spawning || heart.Phase == LoveHeartPhase.Flying)
            {
                transform.position = center;
                Vector3 facing = player - center;
                facing.y = 0;
                model.gameObject.SetActive(true);
                if (heart.Phase == LoveHeartPhase.Spawning)
                {
                    if (previous != heart.Phase)
                    {
                        flightBlend = 0f;
                        model.speed = 1f;
                        model.Play(Spawn, 0, 0f);
                        Pulse(center, Red, 5f);
                    }
                    if (facing.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(facing);
                    previous = heart.Phase;
                    return;
                }
                if (previous == LoveHeartPhase.Spawning)
                    model.CrossFadeInFixedTime(Fly, FlightBlendSeconds, 0, 0f);
                flightBlend = Mathf.MoveTowards(flightBlend, 1f, Time.deltaTime / FlightBlendSeconds);
                escapeBlend = Mathf.MoveTowards(escapeBlend, heart.Urgency, 6f * Time.deltaTime);
                if (facing.sqrMagnitude > .001f)
                    transform.rotation = Quaternion.LookRotation(facing) *
                        Quaternion.Euler(-FlightPitch * flightBlend - EscapeLean * escapeBlend, 0f, 0f);
                model.speed = Mathf.Lerp(1f, 1.5f, escapeBlend);

                bool warning = heart.Remaining <= heart.WarningSeconds;
                // Lift the near edge of each ring clear of the face in the gameplay camera.
                Vector3 crown = center + Vector3.up * 1.45f;
                if (heart.Age >= nextHeart)
                {
                    float angle = heart.Age * 8f;
                    Vector3 rim = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.85f;
                    Emit(hearts, crown + rim, Vector3.up * 2.4f, warning ? Pink : Red, warning ? .78f : .54f, .85f);
                    nextHeart = heart.Age + (warning ? .05f : .1f);
                }
                if (warning && heart.Age >= nextPulse)
                {
                    Pulse(crown, Pink, 5f);
                    nextPulse = heart.Age + Mathf.Lerp(.16f, .72f, (float)heart.Remaining / heart.WarningSeconds);
                }
            }
            else if (heart.Phase == LoveHeartPhase.Returning)
            {
                if (previous != heart.Phase)
                {
                    Pulse(center, Red, 6f);
                    model.gameObject.SetActive(false);
                    Emit(courier, Vector3.zero, Vector3.zero, Red, 1.65f, heart.ReturnDuration + .2f);
                }
                courier.transform.position = particle;
                if (heart.ReturnProgress >= nextHeart || previous != heart.Phase)
                {
                    Emit(hearts, particle, Vector3.zero, Red, .82f, .24f);
                    nextHeart = heart.ReturnProgress + .025f;
                }
            }
            else
            {
                Hide();
                if (heart.Phase == LoveHeartPhase.Arrived) Pulse(particle, Red, 7f);
                else Pulse(center, Pink, 2f);
            }
            previous = heart.Phase;
        }
    }
}
