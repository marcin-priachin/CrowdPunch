using System.Linq;
using UnityEngine;
using UnityEngine.Playables;

namespace CrowdPunch.Editor.Cartoons
{
    // Keep the facial shape on a private copy. Other shots use the original rig mesh.
    public sealed class SafestBrowClip : PlayableAsset
    {
        public Mesh expression;
        public AnimationCurve lift;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var actor = owner.scene.GetRootGameObjects().Single(g => g.name == "Hero - travel");
            var playable = ScriptPlayable<Brow>.Create(graph);
            var brow = playable.GetBehaviour();
            brow.clip = this;
            brow.skin = actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
            return playable;
        }

        sealed class Brow : PlayableBehaviour
        {
            internal SafestBrowClip clip;
            internal SkinnedMeshRenderer skin;
            Mesh previous;

            public override void ProcessFrame(Playable playable, FrameData info, object playerData)
            {
                if (!skin || !clip.expression || info.effectiveWeight <= 0) { Restore(); return; }
                if (skin.sharedMesh != clip.expression)
                {
                    previous = skin.sharedMesh;
                    skin.sharedMesh = clip.expression;
                }
                skin.SetBlendShapeWeight(0, clip.lift.Evaluate((float)playable.GetTime()));
            }

            void Restore()
            {
                if (skin && previous && skin.sharedMesh == clip.expression)
                {
                    skin.SetBlendShapeWeight(0, 0);
                    skin.sharedMesh = previous;
                }
                previous = null;
            }

            public override void OnBehaviourPause(Playable playable, FrameData info) => Restore();
            public override void OnPlayableDestroy(Playable playable) => Restore();
        }
    }
}
