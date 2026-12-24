using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using UnityEngine.InputSystem;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CrowdPunch.Tests
{
    public sealed class CampaignTests
    {
        private string path;
        private CampaignCatalog catalog;
        [SetUp] public void SetUp()
        {
            path=Path.GetFullPath("Temp/CampaignTests/"+Guid.NewGuid()+".json");
            catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CrowdPunch.Editor.CampaignBuildRegistration.CatalogPath);
        }
        [TearDown] public void TearDown()
        {
            string directory = Path.GetDirectoryName(path);
            if (!Directory.Exists(directory)) return;
            foreach (string file in Directory.GetFiles(directory, Path.GetFileName(path) + "*"))
                File.Delete(file);
        }

        [Test]
        public void Loop007_MenuLaunchKeepsBothFrozenModelsClearOfTheRail()
        {
            var stage = Resources.Load<GameObject>("MenuLaunch");
            Assert.That(stage, Is.Not.Null);
            Assert.That(stage.GetComponentsInChildren<Animator>(true), Is.Empty);
            Assert.That(stage.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(stage.GetComponentsInChildren<EnemyAuthoring>(true), Is.Empty);
            var skins = stage.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (string model in new[] { "Fighter", "Baseline" })
                Assert.That(skins.Any(s => s.enabled && s.sharedMesh && s.transform.IsChildOf(stage.transform.Find(model))), Is.True, model);
            var view = new GameObject("Menu framing test").AddComponent<Camera>();
            var mesh = new Mesh();
            try
            {
                var points = new System.Collections.Generic.List<Vector3>();
                foreach (var skin in skins)
                {
                    skin.BakeMesh(mesh);
                    points.AddRange(mesh.vertices.Select(v => skin.transform.position + skin.transform.rotation * v));
                }
                foreach (float aspect in new[] { 4f/3, 16f/10, 16f/9, 21f/9, 32f/9 })
                {
                    view.aspect = aspect;
                    for (int step = -4; step <= 4; step++)
                    {
                        Mono.Camera.MenuLaunchCamera.SetOrbit(view, Vector3.zero, step * Mathf.PI / 8);
                        var projection = view.projectionMatrix * view.worldToCameraMatrix;
                        foreach (var point in points)
                        {
                            var p = projection.MultiplyPoint(point) * .5f + Vector3.one * .5f;
                            if (p.y < 0 || p.y > 1 || p.x > 1 || p.x < RingsideBackdrop.ArenaEdge(aspect, p.y, false))
                                Assert.Fail($"Menu model clipped at {aspect}, orbit step {step}, viewport {p}");
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(view.gameObject);
            }
        }

        [Test]
        public void Loop007_GoldAndFocusEdgeFollowSelectionWithoutChangingButtonActions()
        {
            var root = new GameObject("Menu focus", typeof(RectTransform));
            try
            {
                int submissions = 0;
                var primary = RingsideUi.Action(root.transform, "Replay Campaign", () => submissions++, true, true);
                var other = RingsideUi.Action(root.transform, "Level Select", () => submissions++, true, false);
                Color Face(Button button) => button.transform.Find("Face").GetComponent<Image>().color;
                bool Edge(Button button) => button.transform.Find("Focus edge").GetComponent<Image>().enabled;

                primary.OnSelect(null);
                Assert.That(Face(primary), Is.EqualTo(RingsideUi.Gold));
                Assert.That(Edge(primary), Is.True);
                primary.OnDeselect(null);
                other.OnSelect(null);
                Assert.That(Face(primary), Is.Not.EqualTo(RingsideUi.Gold));
                Assert.That(Edge(primary), Is.False);
                Assert.That(Face(other), Is.EqualTo(RingsideUi.Gold));
                Assert.That(Edge(other), Is.True);
                Assert.That(submissions, Is.Zero);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [TestCase(GauntletCompletionKind.Gauntlet, 0f)]
        [TestCase(GauntletCompletionKind.Gauntlet, .5f)]
        [TestCase(GauntletCompletionKind.Objective, 1f)]
        [TestCase(GauntletCompletionKind.Boss, 2f)]
        public void Loop006_EndScreenUsesTheReportedEncounterDelay(GauntletCompletionKind kind, float delay)
        {
            var settings = ScriptableObject.CreateInstance<GameRuntimeSettings>();
            var root = new GameObject("Campaign clear timing");
            try
            {
                if (delay > 0f)
                {
                    var fields = new SerializedObject(settings);
                    fields.FindProperty("gauntletEndScreenDelaySeconds").floatValue = .5f;
                    fields.FindProperty("objectiveEndScreenDelaySeconds").floatValue = 1f;
                    fields.FindProperty("bossEndScreenDelaySeconds").floatValue = 2f;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                }

                var sequence = root.AddComponent<GauntletSequence>();
                var sequenceFields = new SerializedObject(sequence);
                sequenceFields.FindProperty("campaign").objectReferenceValue = catalog;
                sequenceFields.FindProperty("gameSettings").objectReferenceValue = settings;
                sequenceFields.ApplyModifiedPropertiesWithoutUndo();
                const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
                var sequenceType = typeof(GauntletSequence);
                var deadline = sequenceType.GetField("endScreenAt", privateInstance);
                var update = sequenceType.GetMethod("Update", privateInstance);
                sequenceType.GetField("currentLevelIndex", privateInstance).SetValue(sequence, 0);
                sequenceType.GetField("observedFailureSequence", privateInstance).SetValue(sequence, GauntletFailureRegistry.Sequence);
                sequenceType.GetProperty(nameof(GauntletSequence.Screen)).SetValue(sequence, CampaignScreen.Playing);
                var progress = new CampaignProgress(path);
                sequenceType.GetProperty(nameof(GauntletSequence.Progress)).SetValue(sequence, progress);

                GauntletCompletionRegistry.ReportCompletion(kind: kind);
                double completedAt = Time.unscaledTimeAsDouble;
                update.Invoke(sequence, null);
                Assert.That(progress.IsComplete(catalog.Get(0).id), Is.True);
                Assert.That(sequence.AcceptedClearSequence, Is.EqualTo(1));
                if (delay > 0f)
                {
                    Assert.That(sequence.Screen, Is.EqualTo(CampaignScreen.Playing));
                    Assert.That((double)deadline.GetValue(sequence),
                        Is.InRange(completedAt + delay, Time.unscaledTimeAsDouble + delay));
                    update.Invoke(sequence, null);
                    Assert.That(sequence.Screen, Is.EqualTo(CampaignScreen.Playing));
                    deadline.SetValue(sequence, Time.unscaledTimeAsDouble);
                    update.Invoke(sequence, null);
                }
                Assert.That(sequence.Screen, Is.EqualTo(CampaignScreen.LevelComplete));
                Assert.That(sequence.AcceptedClearSequence, Is.EqualTo(1));
                Assert.That(deadline.GetValue(sequence), Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, false, true)]
        public void Loop006_ClearCueSignalFollowsTheAcceptedOutcome(bool playerDefeated, bool objectiveFailed, bool finaleVictory)
        {
            var root = new GameObject("Campaign clear arbitration");
            PlayerBridgeRegistry.TryGetBridge(out var previousBridge);
            var health = root.AddComponent<PlayerHealth>();
            var bridge = root.GetComponent<PlayerEcsBridge>();
            try
            {
                PlayerBridgeRegistry.Register(bridge);
                health.ResetHealth();
                var sequence = root.AddComponent<GauntletSequence>();
                const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(GauntletSequence);
                int index = finaleVictory ? catalog.Count - 1 : 6;
                var progress = new CampaignProgress(path);
                type.GetField("campaign", privateInstance).SetValue(sequence, catalog);
                type.GetField("playerHealth", privateInstance).SetValue(sequence, health);
                type.GetField("currentLevelIndex", privateInstance).SetValue(sequence, index);
                type.GetField("observedFailureSequence", privateInstance).SetValue(sequence, GauntletFailureRegistry.Sequence);
                type.GetProperty(nameof(GauntletSequence.Progress)).SetValue(sequence, progress);
                type.GetProperty(nameof(GauntletSequence.Screen)).SetValue(sequence, CampaignScreen.Playing);

                if (playerDefeated) health.ApplyDamage(health.MaxHealth);
                if (objectiveFailed) GauntletFailureRegistry.ReportFailure();
                bridge.EncounterVictory = finaleVictory;
                GauntletCompletionRegistry.ReportCompletion(kind: finaleVictory
                    ? GauntletCompletionKind.Boss : GauntletCompletionKind.Objective);
                var update = type.GetMethod("Update", privateInstance);
                update.Invoke(sequence, null);
                update.Invoke(sequence, null);

                Assert.That(health.IsDefeated, Is.EqualTo(playerDefeated));
                Assert.That(sequence.RunFailed, Is.EqualTo(!finaleVictory));
                Assert.That(sequence.AcceptedClearSequence, Is.EqualTo(finaleVictory ? 1u : 0u));
                Assert.That(progress.IsComplete(catalog.Get(index).id), Is.EqualTo(finaleVictory));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [TestCase(10, "Falling Giants", typeof(DinoBossAuthoring), "Sunlit Border Village", GroundHazardStyle.Default)]
        [TestCase(20, "Rolling Blob", typeof(RollingBossAuthoring), "Emberworks Foundry", GroundHazardStyle.Default)]
        [TestCase(30, "Chicken Run", typeof(ChickenBossAuthoring), "Highland Quarry and Aqueduct", GroundHazardStyle.Default)]
        [TestCase(40, "The Gatekeeper", typeof(BossEncounterAuthoring), "Overgrown Observatory", GroundHazardStyle.Default)]
        [TestCase(50, "Giants Fall Again", typeof(DinoBossAuthoring), "Twilight Necropolis", GroundHazardStyle.Necropolis)]
        [TestCase(60, "Rolling Pressure", typeof(RollingBossAuthoring), "Sunscarred Canyon Outpost", GroundHazardStyle.Canyon)]
        [TestCase(70, "Chicken Crossfire", typeof(ChickenBossAuthoring), "Frostbound Vault", GroundHazardStyle.Vault)]
        [TestCase(80, "Gatekeeper Returns", typeof(BossEncounterAuthoring), "Ashen Crown Citadel", GroundHazardStyle.Citadel)]
        public void Loop002_BossSlotKeepsCampaignIdentityAndUsesChapterDressing(
            int stage, string title, Type bossType, string sceneryName, GroundHazardStyle hazardStyle)
        {
            var level = catalog.Get(stage - 1);
            Assert.That(level.id, Is.EqualTo($"cp-{stage:000}"));
            Assert.That(level.title, Is.EqualTo(title));
            Assert.That(level.scenePath, Does.EndWith($"/Campaign_{stage:00}.unity"));
            var main = EditorSceneManager.OpenPreviewScene(level.scenePath);
            try
            {
                var roots = main.GetRootGameObjects();
                var scenery = roots.Single(go => go.name.StartsWith("Chapter ") && go.name.EndsWith(sceneryName));
                Assert.That(scenery.GetComponentsInChildren<Collider>(true), Is.Empty);
                var reference = roots.SelectMany(go => go.GetComponentsInChildren<Unity.Scenes.SubScene>()).Single();
                string subPath = AssetDatabase.GetAssetPath(reference.SceneAsset);
                Assert.That(subPath, Does.EndWith($"/Campaign_{stage:00}/Campaign_{stage:00} Sub Scene.unity"));
                var sub = EditorSceneManager.OpenPreviewScene(subPath);
                try
                {
                    var subRoots = sub.GetRootGameObjects();
                    var crowd = subRoots.SelectMany(go => go.GetComponentsInChildren<EnemyWaveSequenceAuthoring>()).Single();
                    var owners = new Component[] { crowd.dinoBoss, crowd.rollingBoss, crowd.chickenBoss, crowd.bossEncounter };
                    Assert.That(owners.Single(owner => owner != null).GetType(), Is.EqualTo(bossType));
                    var hazards = subRoots.SelectMany(go => go.GetComponentsInChildren<GroundHazardAppearanceAuthoring>()).ToArray();
                    Assert.That(hazards.Length, Is.EqualTo(stage <= 40 ? 0 : 2));
                    Assert.That(hazards.All(hazard => hazard.style == hazardStyle), Is.True);
                }
                finally { EditorSceneManager.ClosePreviewScene(sub); }
            }
            finally { EditorSceneManager.ClosePreviewScene(main); }
        }




        [TestCase(10, 50)]
        [TestCase(20, 60)]
        [TestCase(30, 70)]
        [TestCase(40, 80)]
        public void Loop002_BossRematchKeepsTheArenaAndPillarGeometry(int introStage, int rematchStage)
        {
            var intro = OpenArena(introStage);
            try
            {
                var rematch = OpenArena(rematchStage);
                try
                {
                    var introGeometry = ColliderGeometry(intro);
                    var rematchGeometry = ColliderGeometry(rematch);
                    Assert.That(introGeometry.Length, Is.GreaterThan(0));
                    Assert.That(rematchGeometry, Is.EqualTo(introGeometry));
                    Assert.That(PillarPositions(rematch), Is.EqualTo(PillarPositions(intro)));
                }
                finally { EditorSceneManager.ClosePreviewScene(rematch); }
            }
            finally { EditorSceneManager.ClosePreviewScene(intro); }

            UnityEngine.SceneManagement.Scene OpenArena(int stage)
            {
                string name = $"Campaign_{stage:00}";
                return EditorSceneManager.OpenPreviewScene($"Assets/CrowdPunch/Scenes/Campaign/{name}/{name} Sub Scene.unity");
            }

            (string Name, Vector3 Position, Quaternion Rotation, Vector3 Scale, Bounds MeshBounds, int Vertices)[] ColliderGeometry(
                UnityEngine.SceneManagement.Scene scene)
            {
                var layout = scene.GetRootGameObjects().Single(go => go.name.StartsWith("Layout - "));
                return layout.GetComponentsInChildren<MeshCollider>(true)
                    .OrderBy(collider => collider.name).ThenBy(collider => collider.transform.position.x)
                    .ThenBy(collider => collider.transform.position.z)
                    .Select(collider => (collider.name, collider.transform.position, collider.transform.rotation,
                        collider.transform.lossyScale, collider.sharedMesh.bounds, collider.sharedMesh.vertexCount))
                    .ToArray();
            }

            Vector3[] PillarPositions(UnityEngine.SceneManagement.Scene scene) => scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<FallingPillarAuthoring>())
                .Select(pillar => pillar.transform.position).OrderBy(position => position.x).ThenBy(position => position.z).ToArray();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Loop007_CaptureAllowsExtraReachTimeAndCancelRestoresInput(bool controller)
        {
            string path = controller ? "<Gamepad>/leftShoulder" : "<Keyboard>/space";
            using var punch = new InputAction("Punch", InputActionType.Button, path);
            var bindings = new SettingsBindings(null, null, punch, null, null, _ => null);
            string result = null;
            punch.Enable();
            try
            {
                bindings.Begin(2, 0, controller, _ => false, message => result = message);
                Assert.That(punch.enabled, Is.False);
                Assert.That(bindings.SecondsRemaining, Is.InRange(24, 25));
            }
            finally { bindings.Cancel(); }
            Assert.That(result, Is.EqualTo("Binding canceled"));
            Assert.That(bindings.SecondsRemaining, Is.Zero);
            Assert.That(punch.enabled, Is.True);
            Assert.That(punch.bindings[0].effectivePath, Is.EqualTo(path));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void Loop007_CorruptBindingCannotBreakOtherActions(int broken)
        {
            var asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions"));
            try
            {
                var actions = new[] { asset["Player/Move"], asset["Player/Look"], asset["Player/Attack"], asset["Player/Dash"], asset["Game/Pause"] };
                int[] slots = { 2, 4, 1, 0, 0 };
                var saved = new string[actions.Length];
                for (int i = 0; i < actions.Length; i++)
                {
                    actions[i].ApplyBindingOverride(slots[i], "<Keyboard>/f" + (i + 1));
                    saved[i] = actions[i].SaveBindingOverridesAsJson();
                    actions[i].RemoveAllBindingOverrides();
                }
                void Restore() => _ = new SettingsBindings(actions[0], actions[1], actions[2], actions[3], actions[4],
                    key => saved[Array.IndexOf(SettingsBindings.ActionLabels, key)]);
                string original = saved[broken];
                saved[broken] = "{";
                Restore();
                for (int i = 0; i < actions.Length; i++)
                    Assert.That(actions[i].bindings[slots[i]].overridePath,
                        Is.EqualTo(i == broken ? null : "<Keyboard>/f" + (i + 1)), actions[i].name);

                saved[broken] = original.Replace("<Keyboard>/f" + (broken + 1), "<Keyboard>/bogusControl");
                Restore();
                Assert.That(actions[broken].bindings[slots[broken]].overridePath, Is.Null);
                saved[broken] = original.Replace(actions[broken].bindings[slots[broken]].id.ToString(), Guid.NewGuid().ToString());
                Restore();
                Assert.That(actions[broken].bindings[slots[broken]].overridePath, Is.Null);
                saved[broken] = original;
                Restore();
                Assert.That(actions[broken].bindings[slots[broken]].overridePath, Is.EqualTo("<Keyboard>/f" + (broken + 1)));
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }

        [Test]
        public void Loop007_SavedSettingsUseMenuRangesAndKeepOffValues()
        {
            foreach (PlayerPreference option in Enum.GetValues(typeof(PlayerPreference)))
            {
                Assert.That(PlayerPreferences.Validate(option, int.MinValue), Is.EqualTo(PlayerPreferences.Default(option)), option.ToString());
                if (option is not (PlayerPreference.Width or PlayerPreference.Height))
                    Assert.That(PlayerPreferences.Validate(option, int.MaxValue), Is.EqualTo(PlayerPreferences.Default(option)), option.ToString());
                int normal = PlayerPreferences.Default(option);
                Assert.That(PlayerPreferences.Validate(option, normal), Is.EqualTo(normal));
            }
            foreach (var option in new[] { PlayerPreference.Master, PlayerPreference.VSync, PlayerPreference.CameraMotion,
                PlayerPreference.Haptics, PlayerPreference.StickDeadZone, PlayerPreference.AntiAliasing })
                Assert.That(PlayerPreferences.Validate(option, 0), Is.Zero);
            Assert.That(PlayerPreferences.Validate(PlayerPreference.StickDeadZone, 95), Is.LessThanOrEqualTo(40));
            Assert.That(PlayerPreferences.MaxDeadZone / 100f, Is.LessThan(InputSystem.settings.defaultDeadzoneMax));
            Assert.That(PlayerPreferences.Validate(PlayerPreference.RenderScale, 85), Is.EqualTo(85));
            Assert.That(PlayerPreferences.Validate(PlayerPreference.FrameLimit, 144), Is.EqualTo(144));
            Assert.That(PlayerPreferences.Validate(PlayerPreference.FrameLimit, 123), Is.EqualTo(-1));
            Assert.That(PlayerPreferences.Validate(PlayerPreference.MouseSensitivity, 25), Is.EqualTo(25));
            Assert.That(PlayerPreferences.Validate(PlayerPreference.ControllerSensitivity, 250), Is.EqualTo(250));
        }

        [Test]
        public void Loop007_DebugDisabledAndSparseFinaleCannotClaimCampaignCompletion()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<GameRuntimeSettings>("Assets/CrowdPunch/Data/Settings/GameRuntimeSettings.asset")
                .EnableDebugPanel, Is.False);
            var progress = new CampaignProgress(path);
            progress.Complete("cp-081");
            var root = new GameObject("Sparse finale");
            try
            {
                var sequence = root.AddComponent<GauntletSequence>();
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                var type = typeof(GauntletSequence);
                type.GetField("campaign", flags).SetValue(sequence, catalog);
                type.GetField("currentLevelIndex", flags).SetValue(sequence, catalog.Count - 1);
                type.GetProperty(nameof(GauntletSequence.Progress)).SetValue(sequence, progress);
                var result = type.GetMethod("CompletedScreen", flags);
                Assert.That(result.Invoke(sequence, null), Is.EqualTo(CampaignScreen.LevelComplete));
                for (int i = 0; i < catalog.Count - 1; i++) progress.Complete(catalog.Get(i).id);
                Assert.That(result.Invoke(sequence, null), Is.EqualTo(CampaignScreen.CampaignComplete));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test] public void Loop007_SaveReloadReplayAndChapterUnlockPreserveProgress()
        {
            var progress=new CampaignProgress(path);
            Assert.That(progress.NextUnfinished(catalog),Is.Zero);
            Assert.That(progress.IsUnlocked(catalog,1),Is.False);
            for(int i=0;i<10;i++) Assert.That(progress.Complete(catalog.Get(i).id),Is.True);
            var reloaded=new CampaignProgress(path);
            Assert.That(reloaded.NextUnfinished(catalog),Is.EqualTo(10));
            Assert.That(reloaded.IsUnlocked(catalog,10),Is.True);
            Assert.That(catalog.Get(10).Available,Is.True,"Chapter Two is now installed.");
            string backupBeforeReplay=File.ReadAllText(path+".bak");
            Assert.That(reloaded.Complete(catalog.Get(0).id),Is.True);
            Assert.That(File.ReadAllText(path+".bak"),Is.EqualTo(backupBeforeReplay));
            Assert.That(new CampaignProgress(path).NextUnfinished(catalog),Is.EqualTo(10));
            Assert.That(reloaded.Reset(),Is.True);
            Assert.That(new CampaignProgress(path).NextUnfinished(catalog),Is.Zero);
        }
        [Test]
        public void Score001_LegacySaveAndReplayKeepBestClearByDefeatsThenPunches()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            const string levelId = "cp-002";
            File.WriteAllText(path, "{\"version\":1,\"completed\":[\"cp-002\"]}");
            var progress = new CampaignProgress(path);
            Assert.That(progress.IsComplete(levelId), Is.True);
            Assert.That(progress.GetBestClear(levelId).IsScored, Is.False);

            Assert.That(progress.Complete(levelId, new LevelClearScore { IsScored = true, Defeats = 19, Punches = 3 }), Is.True);
            Assert.That(progress.Complete(levelId, new LevelClearScore { IsScored = true, Defeats = 20, Punches = 10 }), Is.True);
            Assert.That(progress.Complete(levelId, new LevelClearScore { IsScored = true, Defeats = 20, Punches = 7 }), Is.True);
            string bestSave = File.ReadAllText(path);
            Assert.That(progress.Complete(levelId, new LevelClearScore { IsScored = true, Defeats = 20, Punches = 8 }), Is.True);
            Assert.That(File.ReadAllText(path), Is.EqualTo(bestSave));

            var best = new CampaignProgress(path).GetBestClear(levelId);
            Assert.That(best.Points, Is.EqualTo(2000));
            Assert.That(best.Punches, Is.EqualTo(7));

            var objective = new LevelClearScore
                { IsScored = true, UsesObjectiveScoring = true, ObjectivePoints = 2100, Defeats = 1, Punches = 20 };
            Assert.That(progress.Complete(levelId, objective), Is.True);
            objective.ObjectivePoints = 1800;
            objective.Defeats = 30;
            Assert.That(progress.Complete(levelId, objective), Is.True);
            Assert.That(new CampaignProgress(path).GetBestClear(levelId).Points, Is.EqualTo(2100));
        }

        [TestCase("{\"version\":1,\"resetTicks\":1}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":null}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":42}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":[\"cp-001\",null]}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":[\"cp-001\",\" \"]}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":[],\"completed\":[\"cp-001\"]}")]
        [TestCase("{\"version\":\"1\",\"resetTicks\":1,\"completed\":[]}")]
        [TestCase("{\"version\":1,\"resetTicks\":\"1\",\"completed\":[]}")]
        [TestCase("{\"version\":1,\"resetTicks\":1.5,\"completed\":[]}")]
        [TestCase("{\"version\":1,\"resetTicks\":3155378976000000000,\"completed\":[]}")]
        public void Loop007_MalformedPrimaryRecoversBackupAndPreservesOriginal(string malformed)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            const string backup = "{\"version\":1,\"completed\":[\"cp-001\",\"cp-002\",\"old-content-id\"]}";
            File.WriteAllText(path, malformed);
            File.WriteAllText(path + ".bak", backup);
            byte[] original = File.ReadAllBytes(path);

            var progress = new CampaignProgress(path);
            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.RecoveredBackup));
            Assert.That(progress.NextUnfinished(catalog), Is.EqualTo(2));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
            Assert.That(progress.Complete("cp-003"), Is.True);

            string[] preserved = Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".corrupt-*");
            Assert.That(preserved, Has.Length.EqualTo(1));
            Assert.That(File.ReadAllBytes(preserved[0]), Is.EqualTo(original));
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo(backup));
            var recovered = new CampaignProgress(path);
            Assert.That(recovered.NextUnfinished(catalog), Is.EqualTo(3));
            Assert.That(recovered.IsComplete("old-content-id"), Is.True);
        }

        [Test]
        public void Loop007_MalformedBackupCannotSupersedePrimaryAndIsPreservedBeforeRotation()
        {
            SaveTwoClears();
            const string invalidBackup = "{\"version\":1,\"resetTicks\":1,\"completed\":[9]}";
            File.WriteAllText(path + ".bak", invalidBackup);

            var progress = new CampaignProgress(path);
            Assert.That(progress.NextUnfinished(catalog), Is.EqualTo(2));
            Assert.That(progress.Complete("cp-003"), Is.True);
            string preserved = Directory.GetFiles(Path.GetDirectoryName(path),
                Path.GetFileName(path) + ".bak.corrupt-*").Single();
            Assert.That(File.ReadAllText(preserved), Is.EqualTo(invalidBackup));
            Assert.That(File.ReadAllText(path + ".bak"), Does.Contain("cp-002"));
        }

        [Test] public void Loop007_CorruptPrimaryRecoversBackupWithoutInventingCompletion()
        {
            var progress=new CampaignProgress(path);
            progress.Complete(catalog.Get(0).id); progress.Complete(catalog.Get(1).id);
            File.WriteAllText(path,"broken json");
            var restored=new CampaignProgress(path);
            Assert.That(restored.IsComplete(catalog.Get(0).id),Is.True);
            Assert.That(restored.NextUnfinished(catalog),Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Loop007_ResetSurvivesCorruptOrMissingPrimary(bool missing)
        {
            var progress = SaveTwoClears();
            Assert.That(progress.Reset(), Is.True);
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo(File.ReadAllText(path)));

            if (missing) File.Delete(path);
            else File.WriteAllText(path, "{}");

            var recovered = new CampaignProgress(path);
            AssertEmptyCampaign(recovered);
            Assert.That(recovered.Status, Is.EqualTo(CampaignSaveStatus.RecoveredBackup));
            Assert.That(recovered.Complete("cp-001"), Is.True);

            File.WriteAllText(path, "{}");
            AssertEmptyCampaign(new CampaignProgress(path));
        }

        [Test]
        public void Loop007_FailedResetBackupWriteKeepsThePreviousCampaign()
        {
            var progress = SaveTwoClears();
            string primaryBefore = File.ReadAllText(path);
            string backupBefore = File.ReadAllText(path + ".bak");
            using (File.Open(path + ".bak.tmp", FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                LogAssert.Expect(LogType.Error, new Regex("^The campaign reset could not be saved:"));
                Assert.That(progress.Reset(), Is.False);
                Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.WriteFailed));
            }
            Assert.That(progress.NextUnfinished(catalog), Is.EqualTo(2));
            Assert.That(File.ReadAllText(path), Is.EqualTo(primaryBefore));
            Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo(backupBefore));
        }

        [Test]
        public void Loop007_CommittedBackupWinsIfResetCannotUpdateThePrimary()
        {
            var progress = SaveTwoClears();
            string oldPrimary = File.ReadAllText(path);
            using (File.Open(path + ".tmp", FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                LogAssert.Expect(LogType.Warning, new Regex("^The campaign reset was saved in the backup."));
                Assert.That(progress.Reset(), Is.True);
                Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.ResetSavedInBackup));
                Assert.That(File.ReadAllText(path), Is.EqualTo(oldPrimary));
                var recovered = new CampaignProgress(path);
                AssertEmptyCampaign(recovered);
                Assert.That(recovered.Status, Is.EqualTo(CampaignSaveStatus.RecoveredBackup));
            }

            var reloaded = new CampaignProgress(path);
            Assert.That(reloaded.Complete("cp-001"), Is.True);
            File.WriteAllText(path, "{}");
            AssertEmptyCampaign(new CampaignProgress(path));
        }

        [Test]
        public void Loop007_ReadingAnOlderBuildsResetRepairsItsStaleBackup()
        {
            SaveTwoClears();
            File.WriteAllText(path, "{\"version\":1,\"resetTicks\":1,\"completed\":[]}");
            AssertEmptyCampaign(new CampaignProgress(path));
            File.WriteAllText(path, "{}");
            AssertEmptyCampaign(new CampaignProgress(path));
        }

        private CampaignProgress SaveTwoClears()
        {
            var progress = new CampaignProgress(path);
            Assert.That(progress.Complete("cp-001", new LevelClearScore { IsScored = true, Defeats = 4 }), Is.True);
            Assert.That(progress.Complete("cp-002"), Is.True);
            return progress;
        }

        private void AssertEmptyCampaign(CampaignProgress progress)
        {
            Assert.That(progress.NextUnfinished(catalog), Is.Zero);
            Assert.That(progress.IsComplete("cp-001"), Is.False);
            Assert.That(progress.IsComplete("cp-002"), Is.False);
            Assert.That(progress.IsUnlocked(catalog, 1), Is.False);
            Assert.That(progress.GetBestClear("cp-001").IsScored, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Loop007_LockedPrimaryCannotRollBackCampaign(bool hasBackup)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            const string backup = "{\"version\":1,\"completed\":[\"cp-001\"]}";
            if (hasBackup) File.WriteAllText(path + ".bak", backup);
            File.WriteAllText(path, "{\"version\":1,\"completed\":[\"cp-001\",\"cp-002\",\"cp-003\"]," +
                "\"bestClears\":[{\"id\":\"cp-002\",\"score\":{\"IsScored\":true,\"Defeats\":20,\"Punches\":3}}]}");
            string original = File.ReadAllText(path);

            CampaignProgress progress;
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                progress = new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(catalog), Is.EqualTo(hasBackup ? 1 : 0));
                Assert.That(progress.Complete("cp-004"), Is.False);
                Assert.That(progress.NeedsLocalRetry, Is.True);
                Assert.That(progress.IsComplete("cp-004"), Is.False);
                Assert.That(progress.Reset(), Is.False);
                if (hasBackup) Assert.That(File.ReadAllText(path + ".bak"), Is.EqualTo(backup));
                else Assert.That(File.Exists(path + ".bak"), Is.False);
            }

            Assert.That(File.ReadAllText(path), Is.EqualTo(original));
            Assert.That(progress.RetryPendingClears(out bool superseded), Is.True);
            Assert.That(superseded, Is.False);
            Assert.That(progress.NeedsLocalRetry, Is.False);
            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.Ready));
            Assert.That(progress.Complete("cp-001", new LevelClearScore { IsScored = true, Defeats = 10 }), Is.True);
            Assert.That(progress.Complete("cp-002", new LevelClearScore { IsScored = true, Defeats = 5 }), Is.True);
            var reloaded = new CampaignProgress(path);
            Assert.That(reloaded.NextUnfinished(catalog), Is.EqualTo(4));
            Assert.That(reloaded.GetBestClear("cp-002").Points, Is.EqualTo(2000));
            Assert.That(new CampaignProgress(path + ".bak").NextUnfinished(catalog), Is.EqualTo(4));
        }

        [Test]
        public void Loop007_PendingClearsKeepTheirBestScoreUntilBothCopiesCanBeRead()
        {
            var progress = SaveTwoClears();
            string original = File.ReadAllText(path);
            string backup = path + ".bak";
            using (File.Open(backup, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.That(progress.Complete("cp-003", new LevelClearScore { IsScored = true, Defeats = 8 }), Is.False);
                Assert.That(progress.Complete("cp-003", new LevelClearScore { IsScored = true, Defeats = 5 }), Is.False);
                Assert.That(progress.Complete("cp-004"), Is.False);
                Assert.That(progress.RetryPendingClears(out _), Is.False);
                Assert.That(File.ReadAllText(path), Is.EqualTo(original));
            }

            Assert.That(progress.RetryPendingClears(out _), Is.True);
            var reloaded = new CampaignProgress(path);
            Assert.That(reloaded.NextUnfinished(catalog), Is.EqualTo(4));
            Assert.That(reloaded.GetBestClear("cp-003").Points, Is.EqualTo(800));
        }

        [Test]
        public void Loop007_AResetInTheLockedBackupSupersedesPendingClears()
        {
            SaveTwoClears();
            File.WriteAllText(path + ".bak", "{\"version\":1,\"resetTicks\":1,\"completed\":[]}");
            CampaignProgress progress;
            using (File.Open(path + ".bak", FileMode.Open, FileAccess.Read, FileShare.None))
            {
                progress = new CampaignProgress(path);
                Assert.That(progress.Complete("cp-003"), Is.False);
            }

            Assert.That(progress.RetryPendingClears(out bool superseded), Is.False);
            Assert.That(superseded, Is.True);
            Assert.That(progress.NeedsLocalRetry, Is.False);
            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.LocalClearSuperseded));
            AssertEmptyCampaign(new CampaignProgress(path));
            Assert.That(new CampaignProgress(path).IsComplete("cp-003"), Is.False);
        }

        [Test] public void Loop007_BriefBackupLockDoesNotLoseCompletion()
        {
            var progress=new CampaignProgress(path);
            Assert.That(progress.Complete(catalog.Get(0).id),Is.True);
            Assert.That(progress.Complete(catalog.Get(1).id),Is.True);
            var locked=File.Open(path+".bak",FileMode.Open,FileAccess.Read,FileShare.None);
            var release=System.Threading.Tasks.Task.Run(()=>
            {
                System.Threading.Thread.Sleep(25);
                locked.Dispose();
            });
            try
            {
                Assert.That(progress.Complete(catalog.Get(2).id),Is.True);
                Assert.That(new CampaignProgress(path).NextUnfinished(catalog),Is.EqualTo(3));
            }
            finally { release.Wait(); locked.Dispose(); }
        }
        [Test] public void Loop007_OutOfOrderCompletionDoesNotSkipLockedLevels()
        {
            var progress=new CampaignProgress(path);
            progress.Complete(catalog.Get(9).id);
            Assert.That(progress.NextUnfinished(catalog),Is.Zero);
            Assert.That(progress.IsUnlocked(catalog,10),Is.False);
        }
        [Test] public void Loop007_AllLevelsUnlockedPreservesCompletionAndSavedProgress()
        {
            var progress = new CampaignProgress(path);
            Assert.That(progress.IsUnlocked(catalog, 1), Is.False);
            progress.AllLevelsUnlocked = true;
            for (int i = 0; i < catalog.Count; i++)
            {
                Assert.That(progress.IsUnlocked(catalog, i), Is.True);
                Assert.That(progress.IsComplete(catalog.Get(i).id), Is.False);
            }
            Assert.That(progress.IsUnlocked(catalog, -1), Is.False);
            Assert.That(progress.IsUnlocked(catalog, catalog.Count), Is.False);
            Assert.That(progress.NextUnfinished(catalog), Is.Zero);
            Assert.That(File.Exists(path), Is.False);

            Assert.That(progress.Complete(catalog.Get(catalog.Count - 1).id), Is.True);
            var reloaded = new CampaignProgress(path);
            Assert.That(reloaded.IsComplete(catalog.Get(catalog.Count - 1).id), Is.True);
            Assert.That(reloaded.IsUnlocked(catalog, 1), Is.False);
            Assert.That(reloaded.NextUnfinished(catalog), Is.Zero);

            Assert.That(progress.Reset(), Is.True);
            Assert.That(progress.IsUnlocked(catalog, catalog.Count - 1), Is.True);
            Assert.That(progress.IsComplete(catalog.Get(catalog.Count - 1).id), Is.False);
            progress.AllLevelsUnlocked = false;
            Assert.That(progress.IsUnlocked(catalog, 0), Is.True);
            Assert.That(progress.IsUnlocked(catalog, 1), Is.False);
            Assert.That(new CampaignProgress(path).IsUnlocked(catalog, 1), Is.False);
        }
        [Test]
        public void Loop007_PrebuildChecksStableIdsAvailableScenesAndChapterStarts()
        {
            var copy = UnityEngine.Object.Instantiate(catalog);
            try
            {
                void Validate() => CrowdPunch.Editor.CampaignBuildRegistration.ValidateCampaign(copy);
                Assert.DoesNotThrow(Validate);
                copy.levels[1].id = "renamed";
                Assert.Throws<UnityEditor.Build.BuildFailedException>(Validate);
                copy.levels[1].id = catalog.levels[1].id;
                copy.levels[1].scenePath = "";
                Assert.Throws<UnityEditor.Build.BuildFailedException>(Validate);
                copy.levels[1].scenePath = catalog.levels[1].scenePath;
                copy.chapterStarts[8] = 79;
                Assert.Throws<UnityEditor.Build.BuildFailedException>(Validate);
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [Test] public void Loop007_AllCatalogLevelsCompletedReturnsEndSentinel()
        {
            var progress=new CampaignProgress(path);
            foreach(var level in catalog.levels) progress.Complete(level.id);
            Assert.That(new CampaignProgress(path).NextUnfinished(catalog),Is.EqualTo(catalog.Count));
            Assert.That(progress.IsUnlocked(catalog,catalog.Count),Is.False);
        }
        [Test] public void Loop008_ChapterOneAssetsAreIsolatedAndLargeCrowdIsAuthored()
        {
            Assert.That(catalog.Count,Is.EqualTo(81));
            Assert.That(catalog.levels.Select(l=>l.id).Distinct().Count(),Is.EqualTo(81));
            Assert.That(catalog.levels.Count(l=>l.Available),Is.EqualTo(81));
            var waves=AssetDatabase.FindAssets("t:EnemyWaveSettings",new[]{"Assets/CrowdPunch/Data/Campaign/Waves"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<EnemyWaveSettings>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            Assert.That(waves.Length,Is.EqualTo(219));
            foreach(var wave in waves)
            {
                Assert.That(wave.Enemies.All(e=>e.Settings!=null && e.Settings.EnemyPrefab!=null),Is.True,wave.name);
                Assert.That(wave.Enemies.Sum(e=>e.MinimumCount),Is.EqualTo(wave.TotalEnemyCount),wave.name);
                Assert.That(wave.Enemies.All(e=>AssetDatabase.GetAssetPath(e.Settings).StartsWith("Assets/CrowdPunch/Data/Settings/Enemies/")),Is.True);
                // LOOP-011: scheduled groups should offer a chain when they arrive.
                // Finale specialist entries use independent timers and live in Data/Campaign/Finale.
                int pairEndpoints = wave.LinkedPairCount * 2;
                int remaining = wave.TotalEnemyCount + pairEndpoints + wave.EliteEnemies.Sum(e => e.Count);
                while (remaining > 0)
                {
                    int requested = wave.SpawnMode == EnemyWaveSpawnMode.Batched
                        ? Mathf.Min(remaining, Mathf.Max(1, wave.BatchSize))
                        : remaining;
                    int paired = Mathf.Min(pairEndpoints, ((requested + 1) / 2) * 2);
                    pairEndpoints -= paired;
                    int batch = Mathf.Max(requested, paired);
                    Assert.That(batch, Is.GreaterThanOrEqualTo(2), wave.name + " schedules a one-enemy batch.");
                    remaining -= batch;
                }
            }
            var crossfire = waves.Single(w => w.name == "CP05_02_East_Fire");
            Assert.That(crossfire.Enemies.Select(e => e.MinimumCount), Is.EqualTo(new[] { 5, 2, 1 }));
            Assert.That(crossfire.BatchSize, Is.EqualTo(4));
            var large=waves.Where(w=>w.name.StartsWith("CP08_")).OrderBy(w=>w.name).ToArray();
            Assert.That(large.Select(w=>w.TotalEnemyCount),Is.EqualTo(new[]{32,40,48,56}));
            Assert.That(large.Sum(w=>w.TotalEnemyCount),Is.EqualTo(176));
            var floor=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/CrowdPunch/Data/Campaign/Layouts/Campaign_08_Floor.asset");
            Assert.That(floor.bounds.size.x,Is.EqualTo(88)); Assert.That(floor.bounds.size.z,Is.EqualTo(88));
        }
        [Test] public void Loop006_ChapterOneSceneReferencesRemainValid()
        {
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                for(int i=0;i<10;i++)
                {
                    // Scene changes unload assets: resolve the catalog on each iteration.
                    string mainPath=$"Assets/CrowdPunch/Scenes/Campaign/Campaign_{i+1:00}.unity";
                    var main=EditorSceneManager.OpenScene(mainPath);
                    var marker=UnityEngine.Object.FindFirstObjectByType<GauntletLevel>();
                    Assert.That(marker,Is.Not.Null);
                    var reference=UnityEngine.Object.FindFirstObjectByType<Unity.Scenes.SubScene>();
                    Assert.That(AssetDatabase.GetAssetPath(reference.SceneAsset),Does.StartWith("Assets/CrowdPunch/Scenes/Campaign/"));
                    EditorSceneManager.OpenScene(AssetDatabase.GetAssetPath(reference.SceneAsset));
                    var crowd=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
                    Assert.That(crowd.Waves.All(w=>w!=null),Is.True);
                    Assert.That(crowd.Waves.All(w=>AssetDatabase.GetAssetPath(w).StartsWith("Assets/CrowdPunch/Data/Campaign/")),Is.True);
                    var wall=UnityEngine.Object.FindFirstObjectByType<BarricadeAuthoring>();
                    if(i==3 || i==6)
                    {
                        Assert.That(wall.settings.requiredHits,Is.EqualTo(3));
                        Assert.That(crowd.barricade,Is.EqualTo(wall));
                        if(i!=6) Assert.That(wall.exit.position.z,Is.GreaterThan(wall.transform.position.z));
                    }
                    if (i == 5)
                    {
                        var track = crowd.barricade.GetComponent<TrackObjectAuthoring>();
                        CampaignTrackRouteTests.AssertProgressiveTrack(track, 6);
                        Assert.That(crowd.Waves.Single().TotalEnemyCount, Is.EqualTo(8));
                    }
                    if (i == 8)
                    {
                        Assert.That(crowd.Waves.Select(w => w.TotalEnemyCount), Is.EqualTo(new[] { 22, 26, 32 }));
                        Assert.That(crowd.Waves.Select(w => w.BatchSize), Is.EqualTo(new[] { 6, 8, 8 }));
                        var floor = UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None)
                            .Single(c => c.name == "Continuous Convex Floor");
                        Assert.That(floor.bounds.size.x, Is.EqualTo(50).Within(.001f));
                        Assert.That(floor.bounds.size.z, Is.EqualTo(50).Within(.001f));
                        Assert.That(floor.GetComponent<MeshFilter>().sharedMesh.subMeshCount,
                            Is.EqualTo(floor.GetComponent<MeshRenderer>().sharedMaterials.Length));
                    }
                }
            }
            finally
            {
                if(setup.Any(scene=>scene.isLoaded && scene.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }
    }
}
