using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006. Run once on gameplay opaques, before telegraphs, particles and UI.
    internal sealed class HarvestPrint
    {
#if UNITY_EDITOR
        internal static System.Func<bool> PreviewActive;
#endif
        private readonly UnityEngine.Camera view;
        private readonly GauntletSequence sequence;
        private Material print;
        private readonly HarvestBunting bunting = new();
        private readonly Emberworks foundry = new();
        private readonly JadeFalls quarry = new();
        private readonly Starbloom observatory = new();
        private readonly Ghostlight necropolis = new();
        private readonly HighNoon canyon = new();
        private readonly PolarLight vault = new();
        private readonly EmberCrown citadel = new();
        private readonly Suncrest finale = new();
        private HarvestPrintPass pass;

        internal HarvestPrint(UnityEngine.Camera view, GauntletSequence sequence)
        {
            this.view = view;
            this.sequence = sequence;
        }

        internal static bool IsVillage(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index) != null && campaign.SourceChapterFor(index) == 0;

        internal static bool IsFoundry(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index) != null && campaign.SourceChapterFor(index) == 1;

        internal static bool IsQuarry(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index) != null && campaign.SourceChapterFor(index) == 2;

        internal static bool IsObservatory(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index) != null && campaign.SourceChapterFor(index) == 3;

        internal static bool IsNecropolis(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index) != null && campaign.SourceChapterFor(index) == 4;

        internal static bool IsCanyon(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index) != null && campaign.SourceChapterFor(index) == 5;

        internal static bool IsVault(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index) != null && campaign.SourceChapterFor(index) == 6;

        internal static bool IsCitadel(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index) != null && campaign.SourceChapterFor(index) == 7;

        internal static bool IsFinale(CampaignCatalog campaign, int index) =>
            campaign != null && campaign.Get(index)?.scenePath == Suncrest.ScenePath;

        internal void Enable()
        {
            var shader = Resources.Load<Shader>("Shaders/HarvestPrint");
            if (shader == null || !shader.isSupported) return;
            print = CoreUtils.CreateEngineMaterial(shader);
            pass = new HarvestPrintPass(print);
            print.SetVector("_Drawing", new Vector4(.5f, 0, 0, 0));
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        internal void Disable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            CoreUtils.Destroy(print);
            bunting.Release();
            foundry.Release();
            quarry.Release();
            observatory.Release();
            necropolis.Release();
            canyon.Release();
            vault.Release();
            citadel.Release();
            finale.Release();
            pass = null;
        }

        private void AfterCamera(ScriptableRenderContext context, UnityEngine.Camera camera)
        {
            if (camera != view) return;
            observatory.RestoreFog();
            necropolis.RestoreLighting();
            canyon.RestoreLighting();
            vault.RestoreLighting();
            citadel.RestoreLighting();
            finale.RestoreLighting();
        }

        private void BeforeCamera(ScriptableRenderContext context, UnityEngine.Camera camera)
        {
            if (camera != view || camera.cameraType != CameraType.Game ||
                !camera.TryGetComponent(out UniversalAdditionalCameraData data)) return;
#if UNITY_EDITOR
            if (PreviewActive?.Invoke() == true && camera == UnityEngine.Camera.main) return;
#endif
            HarvestCourt court = null;
            HarvestCourt yard = null;
            HarvestCourt basin = null;
            HarvestCourt garden = null;
            HarvestCourt cemetery = null;
            HarvestCourt outpost = null;
            HarvestCourt glacier = null;
            HarvestCourt fortress = null;
            HarvestCourt skyCourt = null;
            if (sequence != null && sequence.HasCampaign &&
                PlayerBridgeRegistry.TryGetBridge(out var bridge))
            {
                if (bridge.Court.Count > 0)
                {
                    if (IsVillage(sequence.Campaign, sequence.CurrentLevelIndex)) court = bridge.Court;
                    else if (IsFoundry(sequence.Campaign, sequence.CurrentLevelIndex)) yard = bridge.Court;
                    else if (IsQuarry(sequence.Campaign, sequence.CurrentLevelIndex)) basin = bridge.Court;
                    else if (IsNecropolis(sequence.Campaign, sequence.CurrentLevelIndex)) cemetery = bridge.Court;
                    else if (IsCanyon(sequence.Campaign, sequence.CurrentLevelIndex)) outpost = bridge.Court;
                    else if (IsVault(sequence.Campaign, sequence.CurrentLevelIndex)) glacier = bridge.Court;
                    else if (IsFinale(sequence.Campaign, sequence.CurrentLevelIndex)) skyCourt = bridge.Court;
                }
                if (bridge.Court.Count > 0 || bridge.Court.RoundRadius > 0)
                {
                    if (IsObservatory(sequence.Campaign, sequence.CurrentLevelIndex)) garden = bridge.Court;
                    else if (IsCitadel(sequence.Campaign, sequence.CurrentLevelIndex)) fortress = bridge.Court;
                }
            }

            // Stencil bit 4 is also used by the dragon flame silhouette. Read it without consuming it.
            pass.UseStencil = court == null;
            if (court == null) bunting.Release();
            if (yard == null) foundry.Release();
            if (basin == null) quarry.Release();
            if (garden == null) observatory.Release();
            if (cemetery == null) necropolis.Release();
            if (outpost == null) canyon.Release();
            if (glacier == null) vault.Release();
            if (fortress == null) citadel.Release();
            if (skyCourt == null) finale.Release();
            pass.Background = null;
            pass.Scenery = court != null ? bunting.ForCourt(court.Extents) : null;
            if (yard != null)
            {
                var settings = Emberworks.Settings.Default;
#if UNITY_EDITOR
                if (Emberworks.Preview != null && camera == UnityEngine.Camera.main && Emberworks.Preview() is { } preview)
                    settings = preview;
#endif
                foundry.Apply(pass, yard, settings);
            }
            else if (basin != null)
            {
                var settings = JadeFalls.Settings.Default;
#if UNITY_EDITOR
                if (JadeFalls.Preview != null && camera == UnityEngine.Camera.main && JadeFalls.Preview() is { } preview)
                    settings = preview;
#endif
                quarry.Apply(pass, basin, sequence.Campaign.Get(sequence.CurrentLevelIndex).scenePath, settings);
            }
            else if (garden != null)
            {
                var settings = Starbloom.Settings.Default;
#if UNITY_EDITOR
                if (Starbloom.Preview != null && camera == UnityEngine.Camera.main && Starbloom.Preview() is { } preview)
                    settings = preview;
#endif
                observatory.Apply(pass, garden, sequence.Campaign.Get(sequence.CurrentLevelIndex).scenePath, settings);
            }
            else if (cemetery != null)
            {
                var settings = Ghostlight.Settings.Default;
#if UNITY_EDITOR
                if (Ghostlight.Preview != null && camera == UnityEngine.Camera.main && Ghostlight.Preview() is { } preview)
                    settings = preview;
#endif
                necropolis.Apply(pass, cemetery, sequence.Campaign.Get(sequence.CurrentLevelIndex).scenePath, settings);
            }
            else if (outpost != null)
            {
                var settings = HighNoon.Settings.Default;
#if UNITY_EDITOR
                if (HighNoon.Preview != null && camera == UnityEngine.Camera.main && HighNoon.Preview() is { } preview)
                    settings = preview;
#endif
                canyon.Apply(pass, outpost, sequence.Campaign.Get(sequence.CurrentLevelIndex).scenePath, settings);
            }
            else if (glacier != null)
            {
                var settings = PolarLight.Settings.Default;
#if UNITY_EDITOR
                if (PolarLight.Preview != null && camera == UnityEngine.Camera.main && PolarLight.Preview() is { } preview)
                    settings = preview;
#endif
                vault.Apply(pass, glacier, sequence.Campaign.Get(sequence.CurrentLevelIndex).scenePath, settings);
            }
            else if (fortress != null)
            {
                var settings = EmberCrown.Settings.Default;
#if UNITY_EDITOR
                if (EmberCrown.Preview != null && camera == UnityEngine.Camera.main && EmberCrown.Preview() is { } preview)
                    settings = preview;
#endif
                citadel.Apply(pass, fortress, sequence.Campaign.Get(sequence.CurrentLevelIndex).scenePath, settings);
            }
            else if (skyCourt != null)
            {
                var settings = Suncrest.Settings.Default;
#if UNITY_EDITOR
                if (Suncrest.Preview != null && camera == UnityEngine.Camera.main && Suncrest.Preview() is { } preview)
                    settings = preview;
#endif
                finale.Apply(pass, skyCourt, settings);
            }
            print.SetInt("_CharacterMask", court == null ? 4 : 0);
            if (court != null) court.Apply(print);
            else print.SetVector("_Court", Vector4.zero);
            float scenery = court == null ? 0f : 1f;
            print.SetVector("_Layers", new Vector4(1, 2, scenery, scenery));
            print.SetVector("_Fair", new Vector4(scenery, Time.timeSinceLevelLoad, 1, 0));
            data.scriptableRenderer.EnqueuePass(pass);
        }
    }
}
