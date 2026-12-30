using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Cartoons
{
    // Dress the reverse angle with another stretch of the same village. Only
    // renderer instances are needed, and all belong to the Timeline graph.
    public sealed class SafestLaneClip : PlayableAsset
    {
        public float offset = 8.6f;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var p = ScriptPlayable<Street>.Create(graph);
            p.GetBehaviour().Init(owner.scene, offset);
            return p;
        }

        sealed class Street : PlayableBehaviour
        {
            GameObject lane;

            public void Init(Scene scene, float offset)
            {
                var stage = scene.GetRootGameObjects().Single(r => r.name == "Orchard Commons - lane");
                lane = new GameObject("Reverse angle - orchard") { hideFlags = HideFlags.HideAndDontSave };
                lane.SetActive(false);
                SceneManager.MoveGameObjectToScene(lane, scene);
                foreach (var source in stage.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!source.enabled || source.forceRenderingOff) continue;
                    var t = source.transform;
                    if (t.position.z < 6.8f || t.position.z > 27 || Mathf.Abs(t.position.x) > 7.5f) continue;
                    if (!source.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                    var go = new GameObject(t.name) { hideFlags = HideFlags.HideAndDontSave, layer = source.gameObject.layer };
                    go.transform.SetParent(lane.transform, false);
                    go.transform.SetPositionAndRotation(t.position, t.rotation);
                    go.transform.localScale = t.lossyScale;
                    go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = source.sharedMaterials;
                    renderer.shadowCastingMode = source.shadowCastingMode;
                    renderer.receiveShadows = source.receiveShadows;
                    renderer.renderingLayerMask = source.renderingLayerMask;
                    if (source.bounds.size.x > 20) go.transform.position += new Vector3(0, -.01f, 20);
                }
                lane.transform.SetPositionAndRotation(Vector3.forward * offset, Quaternion.Euler(0, 180, 0));
            }

            public override void ProcessFrame(Playable p, FrameData info, object binding)
            {
                if (lane) lane.SetActive(info.effectiveWeight > 0);
            }

            public override void OnBehaviourPause(Playable p, FrameData info)
            {
                if (lane) lane.SetActive(false);
            }

            public override void OnPlayableDestroy(Playable p)
            {
                if (lane) Object.DestroyImmediate(lane);
            }
        }
    }
}
