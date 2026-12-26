Shader "Hidden/CrowdPunch/ArtLab/Ghostlight"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 _Night; // atmosphere, blend, animation clock, spirit flames
        #include "Assets/CrowdPunch/Shaders/Cel/CourtBoundary.hlsl"
        float Hash(float2 p)
        {
            float3 h=frac(p.xyx*float3(.1031,.1030,.0973));
            h+=dot(h,h.yzx+33.33);
            return frac((h.x+h.y)*h.z);
        }

        float Noise(float2 p)
        {
            float2 i=floor(p), f=smoothstep(0,1,frac(p));
            return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
        }

        float4 Mist(float3 p, float outside)
        {
            // Independent layers of mist follow the scene's existing fourteen-second breathing cycle.
            float wave=sin(_Night.z*.448799);
            float2 drift=(p.xz-float2(.48,.22)*_Night.z)*.105;
            float roll=Noise(drift)+.26*Noise(drift*2.7);
            float low=1-smoothstep(-.8,2.63+wave*.91+roll*1.68,p.y);
            float3 bank=lerp(float3(.047,.14,.255),float3(.147,.56,.566),saturate(roll*.82+.13*wave));
            return float4(bank,low*.89*smoothstep(1.51,7,outside));
        }

        // The extra mesh draws after the opaque fog. Include the thin veil above
        // the dense bank so even the highest tips and their halos soften together.
        float4 TorchMist(float3 p)
        {
            float along;
            float outside=-Boundary(p.xz,along);
            float4 mist=Mist(p,outside);
            float veil=.32+.16*smoothstep(5,20,outside);
            mist.a=_Night.x*lerp(veil,1,mist.a);
            return mist;
        }
        ENDHLSL
        Pass
        {
            Name "Firebreak"
            Stencil { Ref 4 ReadMask 4 WriteMask 0 Comp NotEqual Pass Keep }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Assets/CrowdPunch/Shaders/Cel/SceneryHighlights.hlsl"
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _Stone;
            float4 _Crypts[16], _Towers[2], _Caps[6], _Buildings;


            float Band(float d, float halfWidth, float aa)
            {
                return 1-smoothstep(halfWidth-aa,halfWidth+aa,abs(d));
            }

            float3 Sky(float3 ray)
            {
                float3 sky=lerp(float3(.55,.168,.34),float3(.118,.057,.31),smoothstep(.01,.32,ray.y));
                sky=lerp(sky,float3(.016,.017,.103),smoothstep(.27,.58,ray.y));
                float2 plane=ray.xz/(1.2+ray.y);
                float2 cell=plane*31;
                float2 center=.2+.6*float2(Hash(floor(cell)),Hash(floor(cell)+7));
                float star=Band(length(frac(cell)-center),.041,.033)*step(.82,Hash(floor(cell)-3));
                sky+=SCENERY_LIGHT(float3(.74,.8,1), 1.48)*star*smoothstep(.15,.43,ray.y);
                float3 moon=normalize(float3(.286,.202,1));
                float r=length(ray-moon);
                sky+=float3(.12,.25,.27)*exp2(-r*r*31);
                float phase=length(ray-normalize(moon+float3(.039,.031,0)));
                float crescent=Band(r,.097,.0015)*smoothstep(.079,.082,phase);
                sky=lerp(sky,SCENERY_LIGHT(float3(.96,1.28,.96), 1.43),crescent);
                float2 uv=plane*4+float2(.018,-.012)*_Night.z;
                float cloud=ray.y+.09*Noise(uv)+.039*Noise(uv*2.7);
                float veil=Band(cloud-.214,.024,.004)+Band(cloud-.37,.042,.005);
                float3 lilac=float3(.235,.116,.327)+float3(.14,.07,.092)*Band(cloud-.238,.003,.004);
                return lerp(sky,lilac,veil*.56*smoothstep(.071,.17,r));
            }

            // Pointed arch and a narrow keystone. Keep repeated ornament at the outside rail.
            float3 Inlay(float3 c, float along, float y, float aa)
            {
                float x=abs(frac(along/6+.5)-.5)*2;
                float arch=.68-1.08*(2*x-x*x);
                float curve=Band(y-arch,.061,aa);
                float gem=Band(x*3.4+abs(y-.04),.41,aa);
                float trim=Band(abs(y)-.88,.054,aa);
                float3 iron=c*.34+float3(.012,.017,.061);
                float3 silver=c*.54+float3(.212,.306,.442);
                float3 paint=lerp(iron,silver,saturate(curve+trim));
                return lerp(paint,float3(.22,.82,.71),gem);
            }

            float3 Slate(float3 c, float2 p, float edge, float along, float aa)
            {
                if (_Stone.x>0)
                {
                    float2 drift=(p-float2(.77,-.36)*_Night.z)*float2(.046,.074);
                    float mist=Noise(drift)+.23*Noise(drift*2.7);
                    float light=(.23+.77*smoothstep(.49,.69,mist))*smoothstep(0,11,edge);
                    float3 shade=c*float3(.81,.8,1.32)+float3(.047,.031,.086);
                    float3 pool=c*float3(.89,1.66,1.58)+float3(.054,.146,.15);
                    c=lerp(shade,pool,light);
                    c+=float3(.021,.055,.058)*Band(mist-.68,.025,.048)*light;
                }
                if (_Stone.y>0)
                {
                    float2 cell=p/float2(6,4);
                    cell.x+=frac(floor(cell.y)*.5);
                    float2 q=(frac(cell)-.5)*float2(6,4);
                    float2 inset=float2(3,2)-abs(q);
                    float variation=Hash(floor(cell));
                    float tooth=Noise(p*2.6);
                    float cut=.18+.37*variation;
                    float seam=min(min(inset.x,inset.y),.71*(inset.x+inset.y-cut))+.113*(tooth-.5);
                    float lip=inset.x<inset.y ? step(0,q.x) : step(0,q.y);
                    c*=lerp(float3(.86,.91,.97),float3(1.11,1.07,1.06),variation);
                    float fade=1-smoothstep(.065,.24,aa);
                    c*=1+.044*(tooth-.5)-fade*(.43*Band(seam,.063,aa)+.14*(1-lip)*Band(seam-.16,.07,aa));
                    c+=float3(.066,.09,.11)*lip*Band(seam-.165,.059,aa)*fade;
                }
                if (_Stone.z>0 && edge<3.36)
                {
                    float y=(edge-1.46)*.91;
                    c=lerp(c,Inlay(c,along,y,aa),Band(y,1.03,aa)*.88);
                    c+=float3(.065,.14,.15)*Band(edge-2.95,.053,aa);
                }
                return c;
            }

            float3 Carving(float3 c, float3 p, float edge, float along, float aa)
            {
                if (edge<.035)
                {
                    float seam=abs(frac(along/6)-.5)*6;
                    float3 wall=Inlay(c,along,(p.y+.06)*1.28,aa);
                    wall*=1-.49*Band(seam,.069,aa)+.18*Band(seam-.144,.038,aa);
                    float3 cap=c*float3(1.31,1.49,1.52)+float3(.085,.124,.143);
                    return lerp(wall,cap,smoothstep(.64,.69,p.y));
                }
                float brightness=dot(c,float3(.21,.72,.07));
                float chroma=max(c.r,max(c.g,c.b))/max(.002,min(c.r,min(c.g,c.b)));
                float rock=smoothstep(-.92,-.72,p.y)*(1-smoothstep(2.4,3.8,chroma));
                float vein=p.y+.21*sin(p.x*1.1+p.z*.55)+.12*sin(p.z*1.7);
                float3 body=c*float3(.52,.65,1.11)+float3(.018,.021,.053);
                float3 slab=c*float3(1.22,1.68,1.53)+float3(.11,.135,.18);
                float3 paint=lerp(body,slab,smoothstep(.078,.145,brightness));
                paint+=float3(.048,.19,.175)*Band(vein-.12,.053,aa);
                return lerp(c,paint,rock);
            }

            float3 Crypt(float3 c, float3 p, float4 site, float aa)
            {
                float2 delta=p.xz-site.xy;
                float width=site.z;
                if (dot(delta,delta)>width*width) return c;
                float s,co;
                sincos(site.w,s,co);
                float2 q=mul(float2x2(co,-s,s,co),delta);
                if (abs(q.x)>width*.5+.56 || abs(q.y)>width*.39+.86) return c;
                float h=p.y+.62;
                float eave=width*.64;
                float3 copper=float3(.54,.235,.117);
                float3 lamp=SCENERY_LIGHT(float3(1.34,.491,.089), 1.36);
                float3 slate=c*float3(.46,.59,.93)+float3(.016,.017,.05);
                if (h>eave+.34)
                {
                    float top=eave+.35+.28*width;
                    if (h>top) return c+float3(.051,.035,.086);
                    float ridge=top-abs(q.x)*(.28*width/(width*.5+.45));
                    float3 roof=slate+float3(.014,.019,.053);
                    float rake=Band(h-ridge,.136,aa)*smoothstep(width*.39+.34,width*.39+.43,abs(q.y));
                    roof=lerp(roof,copper,rake);
                    float2 cut=float2(q.x,h-(eave+.35+width*.11))/width;
                    float lancet=abs(cut.x)*1.32+abs(cut.y)*.79;
                    float window=Band(lancet,.057,aa/width);
                    return lerp(roof,lamp,window)+float3(.18,.044,.007)*exp2(-lancet*14);
                }
                float3 wall=c*float3(1.31,1.08,1.17);
                if (h>eave-.02) return lerp(slate,copper,Band(h-eave-.2,.061,aa));
                if (q.y< -width*.38 && abs(q.x)<width*.125 && h<eave*.77)
                {
                    float2 door=float2(abs(q.x)/width,h/eave);
                    float arch=.69-1.6*min(.093,door.x);
                    float frame=Band(door.y-arch,.016,aa/width)*step(door.x,.096)
                        +Band(door.x-.093,.007,aa/width)*step(door.y,.54);
                    wall=lerp(slate,lamp,saturate(frame));
                    wall+=float3(.22,.069,.008)*Band(door.y-arch,.013,.105);
                }
                return wall;
            }

            float3 Cemetery(float3 c, float3 p, float outside, float aa)
            {
                float value=dot(c,float3(.21,.72,.07));
                float3 paint=max(0,c*float3(2.06,2.13,1.8)+float3(.012,.008,.034));
                paint+=float3(.032,.036,.057)*smoothstep(.014,.062,value);
                if (outside>11 && outside<44 && p.y>-.7)
                {
                    for (int i=0; i<(int)_Buildings.x; i++)
                        paint=Crypt(paint,p,_Crypts[i],aa);
                    for (int j=0; j<(int)_Buildings.y; j++)
                    {
                        // Normalize rotated and shorter belfries to the Firebreak tower profile.
                        float4 site=_Towers[j];
                        float s,co;
                        sincos(site.w,s,co);
                        float3 q=p-float3(site.x,-1.12,site.y);
                        q.xz=mul(float2x2(co,-s,s,co),q.xz);
                        q*=17/site.z;
                        float x=max(abs(q.x),abs(q.z));
                        if (x>3.18) continue;
                        float u=min(abs(q.x),abs(q.z));
                        float slot=Band(abs(u-1.02)+.52*max(0,q.y-8.8),.49,aa)*smoothstep(4,4.14,q.y);
                        float mullion=Band(q.y-8.38,.093,aa)+Band(q.y-5.67,.074,aa);
                        paint=lerp(paint,SCENERY_LIGHT(float3(1.17,.423,.084), 1.41),slot*(1-mullion));
                        paint+=float3(.59,.236,.067)*Band(q.y-10.96,.14,aa);
                        if (q.y>11.74 && q.y<14.94 && x<1.53) paint=SCENERY_LIGHT(float3(1.22,.55,.124), 1.41);
                    }
                }
                float3 farMist=lerp(float3(.09,.04,.204),float3(.344,.095,.269),smoothstep(2,18,p.y));
                paint=lerp(paint,farMist,.76*smoothstep(22,61,outside));
                float4 mist=Mist(p,outside);
                return lerp(paint,mist.rgb,mist.a);
            }

            // Project onto the real enclosure planes. Only fragments behind a flame receive its halo.
            float3 Glow(float3 direction, float distanceToSurface)
            {
                float glow=0;
                for (int i=0; i<(int)_Buildings.z; i++)
                {
                    float4 cap=_Caps[i];
                    float2 offset=cap.xy-_WorldSpaceCameraPos.xz;
                    float2 ray=direction.xz;
                    if (cap.z<0) { offset=offset.yx; ray=ray.yx; }
                    if (abs(ray.y)<.001) continue;
                    float dist=offset.y/ray.y;
                    if (dist<0 || dist>distanceToSurface) continue;
                    float x=dist*ray.x-offset.x;
                    float spacing=abs(cap.z);
                    if (abs(x)>.5*cap.w*spacing) continue;
                    // Even rows straddle the midpoint, odd rows have a light on it.
                    float slot=clamp(floor(x/spacing+cap.w*.5),0,cap.w-1);
                    float center=(slot+.5-cap.w*.5)*spacing;
                    float2 delta=float2(x-center,_WorldSpaceCameraPos.y+dist*direction.y-3.13);
                    if (dot(delta,delta)>14) continue;
                    float2 lamp=cap.xy+(cap.z<0 ? float2(0,center) : float2(center,0));
                    float haze=TorchMist(float3(lamp.x,3.13,lamp.y)).a;
                    glow+=exp2(-dot(delta,delta)*.69)*(1-haze);
                }
                return float3(.021,.34,.24)*glow;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv=input.texcoord;
                half4 source=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv);
                float z=SampleSceneDepth(uv);
                float depth=LinearEyeDepth(z,_ZBufferParams);
                #if !UNITY_REVERSED_Z
                    z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
                #endif
                float3 p=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
                float along;
                float edge=Boundary(p.xz,along);
                float aa=clamp(depth/_ScaledScreenParams.y*1.17,.012,.33);
                float3 c=source.rgb;
                if (depth>=.999*_ProjectionParams.z)
                {
                    if (_Night.x>0) c=Sky(normalize(p-_WorldSpaceCameraPos));
                }
                else if (edge< -1.51)
                {
                    if (_Night.x>0) c=Cemetery(c,p,-edge,aa);
                }
                else if (edge>0 && abs(p.y+1)<.024)
                    c=Slate(c,p.xz,edge,along,aa);
                else if (_Stone.w>0 && p.y>=-1.03)
                    c=Carving(c,p,edge,along,aa);
                if (_Night.w>0 && (edge< -1.51 || depth>=.999*_ProjectionParams.z))
                {
                    float3 ray=p-_WorldSpaceCameraPos;
                    c+=Glow(normalize(ray),length(ray));
                }
                return half4(lerp(source.rgb,c,_Night.y),source.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Spirit flames"
            ZTest LEqual ZWrite On Cull Off Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Lantern
            #pragma fragment Flame
            #include_with_pragmas "Assets/CrowdPunch/Shaders/Cel/SceneryHighlights.hlsl"
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"
            struct Vertex { float3 position : POSITION; float4 motion : TEXCOORD0; half4 color : COLOR; };
            struct Surface { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; half4 color : COLOR; };

            Surface Lantern(Vertex v)
            {
                Surface o;
                float3 p=v.position;
                float t=v.motion.x;
                float phase=_Night.z*3.1+v.motion.y-2.7*t;
                p.x+=t*t*(.32*sin(phase)+.17*sin(phase*1.67));
                p.z+=t*t*.19*cos(phase*1.36);
                p.y+=t*(.19*sin(phase*1.44)+.12*sin(phase));
                o.clipPos=TransformWorldToHClip(p);
                o.world=p;
                o.color=half4(v.color.rgb,v.motion.z);
                return o;
            }

            half4 Flame(Surface i) : SV_Target
            {
                float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
                float3 view=normalize(_WorldSpaceCameraPos-i.world);
                if (dot(n,view)<0) n=-n;
                ClipCameraSideScenery(i.world,i.clipPos.xy,1);
                float key=dot(n,float3(-.57,.76,-.31));
                float3 paint=i.color.rgb*(.56+.64*step(.08,key));
                paint+=float3(.084,.202,.24)*step(.67,key);
                if (i.color.a>.5) paint=SCENERY_LIGHT(i.color.rgb, 1 + .46 * smoothstep(.8,1.45,i.color.g))*(.73+.38*step(.42,dot(n,view)));
                float4 mist=TorchMist(i.world);
                return half4(lerp(paint,mist.rgb,mist.a),_Night.y);
            }
            ENDHLSL
        }
    }
}
