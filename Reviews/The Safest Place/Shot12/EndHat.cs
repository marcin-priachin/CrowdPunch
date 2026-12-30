// Execute from the Agent A Unity Pipeline in Edit Mode. The preview scene is disposable.
using System;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEditor;
using UnityEditor.SceneManagement;
using CrowdPunch.Editor.Marketing;
using Object=UnityEngine.Object;

public static class EndHat
{
    const string Dir="Library/SafestPlace/12/hat/";
    const string Stage="Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity";
    const BindingFlags Methods=BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Public|BindingFlags.Instance;

    public static string Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Needs Edit Mode");
        Directory.CreateDirectory(Dir);
        var scene=EditorSceneManager.OpenPreviewScene(Stage);
        MarketingComposition art=null;
        Texture2D size=null;
        IDisposable geo=null;
        try
        {
            var roots=scene.GetRootGameObjects();
            var director=roots.SelectMany(r=>r.GetComponentsInChildren<PlayableDirector>()).Single();
            director.timeUpdateMode=DirectorUpdateMode.Manual;
            director.time=0; director.Evaluate();
            var actor=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="Ranged");
            var hat=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(h=>h.name=="Hat 06");
            var assembly=typeof(StudioRenderer).Assembly;
            var look=assembly.GetType("CrowdPunch.Editor.Cartoons.CartoonLook",true);
            art=(MarketingComposition)look.GetMethod("Create",Methods).Invoke(null,new object[]{File.ReadAllText("Reviews/The Safest Place/Standoff.json")});
            var layer=art.layers[2];
            layer.outline=.031f;
            layer.ink=new Color(.085f,.044f,.15f,1);
            art.layers=new(){art.layers[0],layer};
            size=new Texture2D(896,896,TextureFormat.RGBA32,false);
            art.layers[0].image=size; art.layers[0].layout.visible=false;
            var geometry=assembly.GetType("CrowdPunch.Editor.Marketing.StudioGeometry",true);
            geo=(IDisposable)Activator.CreateInstance(geometry,new object[]{false});
            geometry.GetMethod("Capture",Methods).Invoke(geo,new object[]{layer,hat.transform});
            var bounds=(Bounds)geometry.GetField("bounds",Methods).GetValue(geo);
            var poses=Array.CreateInstance(geometry,2); poses.SetValue(geo,1);
            var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();
            camera.enabled=false;
            camera.orthographic=true;
            camera.aspect=1;
            camera.orthographicSize=.76f*Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            var draw=typeof(StudioRenderer).GetMethod("Draw",Methods);
            var output=Output.Standard.Single(o=>o.Key==Format.Story);
            void Pose(int i,float pitch,float yaw,float roll)
            {
                var r=Quaternion.Euler(pitch,yaw,0)*Quaternion.Euler(0,0,roll);
                camera.transform.SetPositionAndRotation(bounds.center-r*Vector3.forward*3,r);
                var tex=(Texture2D)draw.Invoke(null,new object[]{art,output,1,true,false,camera,poses});
                try{File.WriteAllBytes(Dir+i.ToString("D3")+".png",tex.EncodeToPNG());}
                finally{Object.DestroyImmediate(tex);}
            }
            // Spin around the baked hat. Zero degrees of view roll still includes the caster's characteristic lean.
            float Key(int f,params float[] list)
            {
                for(int i=2;i<list.Length;i+=2)
                    if(f<=list[i])return Mathf.SmoothStep(list[i-1],list[i+1],(f-list[i-2])/(list[i]-list[i-2]));
                return list.Last();
            }
            for(int f=7;f<=65;f++)
            {
                float pitch=Key(f,7,-24,24,17,40,9,43,17,49,6,56,11,65,9);
                float yaw=Key(f,7,-57,32,89,42,69,50,78,59,71,65,72);
                float roll=Key(f,7,-65,30,18,40,-5,43,-10,49,0,55,-7,61,-4,65,-5);
                Pose(f,pitch,yaw,roll);
            }
            return "Hat 06 from Ranged. "+bounds+" actor "+actor.eulerAngles+" root "+hat.rootBone.eulerAngles;
        }
        finally
        {
            geo?.Dispose();
            if(art) Object.DestroyImmediate(art);
            if(size) Object.DestroyImmediate(size);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
