using System.Collections.Generic;
using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CrowdPunch.Mono.Camera
{
    // Owns the campaign's runtime pipeline and applies preferences to its gameplay camera.
    [DefaultExecutionOrder(-100)]
    internal sealed class GameplayGraphics : MonoBehaviour
    {
        internal const int MinPaperWhite = HdrDisplayPreferences.MinScene;
        internal const int DefaultPaperWhite = 300;
        internal const int MaxPaperWhite = HdrDisplayPreferences.MaxWhite;
        internal const int MinUiWhite = HdrDisplayPreferences.MinUi;
        internal const int MinPeak = HdrDisplayPreferences.MinPeak;
        internal const int MaxPeak = HdrDisplayPreferences.MaxPeak;
        internal static string MonitorKey { get; private set; }
        internal static int PaperWhiteNits => manualPaperWhite ?? automaticPaperWhite;
        internal static int UiWhiteNits => manualUiWhite ?? automaticPaperWhite;
        internal static int PeakNits => manualPeak.HasValue ? ClampPeak(manualPeak.Value) : detectedPeak;
        internal static bool AutomaticPaperWhite => !manualPaperWhite.HasValue;
        internal static bool AutomaticUiWhite => !manualUiWhite.HasValue;
        internal static bool AutomaticPeak => !manualPeak.HasValue;
        internal static int WindowsWhiteNits { get; private set; }
        internal static int DisplayPeakNits { get; private set; }
        internal static RectTransform CalibrationStrip { get; set; }
        internal static bool HdrHighlights { get; private set; }
        private static readonly int HighlightId = Shader.PropertyToID("_CrowdPunchHdrHighlights");
        private static int? manualPaperWhite, manualUiWhite, manualPeak;
        private static int automaticPaperWhite = DefaultPaperWhite;
        private static int detectedPeak = 1000;
        private float detectedBlack;

        private static GameplayGraphics active;
        private CombatFeedbackSettings feedback;
        private System.IntPtr monitor;
        private DisplayInfo display;
        private bool monitorChecked;
        private bool restoreMonitorMode;
        private double nextMonitorCheck;
        private bool outputActive;
        private HdrUiPass uiPass;
        private Volume hdrVolume;
        private Tonemapping hdrTone;
        private readonly HashSet<UniversalRenderPipelineAsset> levelPipelines = new HashSet<UniversalRenderPipelineAsset>();
        private UniversalRenderPipelineAsset pipeline;
        private RenderPipelineAsset previousPipeline;
        private UniversalAdditionalCameraData cameraData;
        private AntialiasingMode previousAntiAliasing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPaperWhite()
        {
            manualPaperWhite = manualUiWhite = manualPeak = null;
            MonitorKey = null;
            automaticPaperWhite = DefaultPaperWhite;
            WindowsWhiteNits = DisplayPeakNits = 0;
            detectedPeak = 1000;
            CalibrationStrip = null;
            SetHighlights(false);
        }

        internal void Configure(CombatFeedbackSettings settings) => feedback = settings;

        private void Update()
        {
            if (active != this || Application.isEditor) return;
            var output = HDROutputSettings.main;
            bool hdr = output.available && output.active;
            UpdateHighlights(hdr, feedback);
            bool activated = hdr && !outputActive;
            if (!hdr && outputActive)
            {
                uiPass?.ReleaseTarget();
                if (hdrVolume != null) hdrVolume.enabled = false;
            }
            outputActive = hdr;
            if (output.available && (activated || Time.unscaledTimeAsDouble >= nextMonitorCheck))
                CheckMonitor(activated);
            if (restoreMonitorMode && output.available && !PlayerDisplayPreferences.ConfirmingDisplay
                && !output.HDRModeChangeRequested)
            {
                restoreMonitorMode = false;
                PlayerDisplayPreferences.ApplyHdrPreference(MonitorKey, false);
            }
        }

        private void OnEnable()
        {
            if (active == this) RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        private void BeforeCamera(ScriptableRenderContext context, UnityEngine.Camera camera)
        {
            if (cameraData == null || cameraData.gameObject != camera.gameObject) return;
            if (!outputActive || (UiWhiteNits == PaperWhiteNits && CalibrationStrip == null))
            {
                uiPass?.ReleaseTarget();
                return;
            }
            uiPass ??= new HdrUiPass();
            cameraData.scriptableRenderer.EnqueuePass(uiPass);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && active == this && !Application.isEditor && HDROutputSettings.main.available)
                CheckMonitor(true);
        }

        internal static void UpdateHighlights(bool hdrActive, CombatFeedbackSettings settings)
        {
            bool enabled = hdrActive && settings != null && !settings.UseReducedFlashes;
            if (enabled != HdrHighlights) SetHighlights(enabled);
        }

        private static void SetHighlights(bool enabled)
        {
            HdrHighlights = enabled;
            Shader.SetGlobalFloat(HighlightId, enabled ? 1f : 0f);
        }

        private void OnDisable()
        {
            if (active != this) return;
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            uiPass?.Dispose();
            uiPass = null;
            if (hdrVolume != null) hdrVolume.enabled = false;
            outputActive = false;
            SetHighlights(false);
        }

        private void CheckMonitor(bool force)
        {
            nextMonitorCheck = Time.unscaledTimeAsDouble + .5;
            var current = WindowsSdrWhite.GameMonitor();
            var currentDisplay = Screen.mainWindowDisplayInfo;
            if (!force && monitorChecked && MonitorKey != null && display.Equals(currentDisplay)
                && (current == System.IntPtr.Zero || current == monitor)) return;
            var key = HdrDisplayPreferences.Identify(current, out int detected);
            // A focus transition can temporarily leave Windows without an active game window.
            if (key == null && monitorChecked && current == System.IntPtr.Zero && display.Equals(currentDisplay))
            {
                key = MonitorKey;
                detected = WindowsWhiteNits;
            }
            bool changed = key != MonitorKey;
            if (changed || (!monitorChecked && key != null))
                LoadCalibration(key);
            if (monitorChecked && changed) restoreMonitorMode = key != null;
            monitorChecked = true;
            display = currentDisplay;
            monitor = current;
            if (!outputActive) return;
            WindowsWhiteNits = detected;
            automaticPaperWhite = ResolvePaperWhite(detected);
            var output = HDROutputSettings.main;
            DisplayPeakNits = Mathf.RoundToInt(output.maxToneMapLuminance);
            detectedPeak = output.maxToneMapLuminance > 0
                ? Mathf.Clamp(Mathf.RoundToInt(output.maxToneMapLuminance), MinPeak, MaxPeak) : 1000;
            detectedBlack = Mathf.Clamp(output.minToneMapLuminance, 0f, 50f);
            ApplyPaperWhite();
            string source = detected > 0 ? $"Windows SDR white={detected}" : "fallback";
            Debug.Log($"[CrowdPunch HDR] Brightness | {source}, paper white={PaperWhiteNits}, UI={UiWhiteNits}, peak={PeakNits} nits, automatic peak={AutomaticPeak}");
        }

        private static void LoadCalibration(string key)
        {
            MonitorKey = key;
            (manualPaperWhite, manualUiWhite, manualPeak) = HdrDisplayPreferences.LoadCalibration(key);
        }

        internal static void SaveCalibration(string key)
        {
            if (key == MonitorKey)
                HdrDisplayPreferences.SaveCalibration(key, manualPaperWhite, manualUiWhite, manualPeak);
        }

        internal static int ResolvePaperWhite(int detected) =>
            detected > 0 ? Mathf.Clamp(detected, MinPaperWhite, MaxPaperWhite) : DefaultPaperWhite;

        private void Awake()
        {
            if (active != null || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset source) return;

            active = this;
            previousPipeline = QualitySettings.renderPipeline;
            pipeline = Instantiate(source);
            pipeline.name = "Crowd Punch - graphics settings";
            pipeline.hideFlags = HideFlags.DontSave;
            ApplyScale(pipeline);
            QualitySettings.renderPipeline = pipeline;

            var camera = UnityEngine.Camera.main;
            if (camera != null && camera.TryGetComponent(out cameraData))
                previousAntiAliasing = cameraData.antialiasing;
            ApplyCamera();
        }

        internal static void SetPaperWhite(int nits)
        {
            manualPaperWhite = Mathf.Clamp(nits, MinPaperWhite, MaxPaperWhite);
            if (active != null) active.ApplyPaperWhite();
        }

        internal static void UseAutomaticPaperWhite()
        {
            manualPaperWhite = null;
            if (active == null) return;
            if (active.outputActive) active.CheckMonitor(true);
            else if (active.hdrTone != null) active.ApplyPaperWhite();
        }

        internal static void SetUiWhite(int nits) => manualUiWhite = Mathf.Clamp(nits, MinUiWhite, MaxPaperWhite);
        internal static void UseAutomaticUiWhite() => manualUiWhite = null;

        // Keep the manual ceiling above diffuse white even when white changes later.
        internal static int ClampPeak(int nits) => Mathf.Clamp(nits, Mathf.Max(MinPeak, PaperWhiteNits + 1), MaxPeak);

        internal static void SetPeak(int nits)
        {
            manualPeak = ClampPeak(nits);
            if (active != null) active.ApplyPaperWhite();
        }

        internal static void UseAutomaticPeak()
        {
            manualPeak = null;
            if (active != null && active.hdrTone != null) active.ApplyPaperWhite();
        }

        internal static void ResetCalibration()
        {
            manualUiWhite = manualPeak = null;
            UseAutomaticPaperWhite();
        }

        private void ApplyPaperWhite()
        {
            if (hdrTone == null)
            {
                // Leave the chapter tone curves intact. Never modify a shared profile.
                hdrVolume = gameObject.AddComponent<Volume>();
                hdrVolume.isGlobal = true;
                hdrVolume.priority = 1000;
                hdrTone = hdrVolume.profile.Add<Tonemapping>();
                hdrTone.detectPaperWhite.Override(false);
                // URP's stock parameter clamps writes at 400 nits.
                hdrTone.paperWhite.max = MaxPaperWhite;
            }
            hdrVolume.enabled = outputActive;
            hdrTone.paperWhite.Override(PaperWhiteNits);
            // URP couples both brightness limits. Retain the monitor's black level when overriding peak.
            hdrTone.detectBrightnessLimits.overrideState = !AutomaticPeak;
            hdrTone.minNits.overrideState = !AutomaticPeak;
            hdrTone.maxNits.overrideState = !AutomaticPeak;
            if (!AutomaticPeak)
            {
                hdrTone.detectBrightnessLimits.value = false;
                hdrTone.minNits.value = detectedBlack;
                hdrTone.maxNits.value = PeakNits;
            }
        }

        internal static void Refresh()
        {
            if (active == null) return;
            ApplyScale(active.pipeline);
            foreach (var levelPipeline in active.levelPipelines) ApplyScale(levelPipeline);
            active.ApplyCamera();
        }

        internal static void RegisterLevelPipeline(UniversalRenderPipelineAsset levelPipeline)
        {
            if (active == null) return;
            active.levelPipelines.Add(levelPipeline);
            ApplyScale(levelPipeline);
        }

        internal static void UnregisterLevelPipeline(UniversalRenderPipelineAsset levelPipeline)
        {
            if (active != null) active.levelPipelines.Remove(levelPipeline);
        }

        private static void ApplyScale(UniversalRenderPipelineAsset target) =>
            target.renderScale = Mathf.Clamp(PlayerPreferences.Gain(PlayerPreference.RenderScale), .7f, 1f);

        private void ApplyCamera()
        {
            if (cameraData == null) return;
            cameraData.antialiasing = PlayerPreferences.Get(PlayerPreference.AntiAliasing) switch
            {
                0 => AntialiasingMode.None,
                1 => AntialiasingMode.FastApproximateAntialiasing,
                _ => AntialiasingMode.SubpixelMorphologicalAntiAliasing
            };
        }

        private void OnDestroy()
        {
            if (active != this) return;
            active = null;
            if (hdrVolume != null)
            {
                Destroy(hdrTone);
                Destroy(hdrVolume.profile);
                Destroy(hdrVolume);
            }
            if (cameraData != null)
                cameraData.antialiasing = previousAntiAliasing;
            var selected = QualitySettings.renderPipeline;
            if (selected == pipeline || selected is UniversalRenderPipelineAsset level && levelPipelines.Contains(level))
                QualitySettings.renderPipeline = previousPipeline;
            Destroy(pipeline);
        }
    }
}
