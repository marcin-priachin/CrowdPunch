Shader "Hidden/CrowdPunch/Suncrest"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 _Suncrest; // sky, preview blend, scaled clock, arches
        static const float3 Gold=float3(1.38,.714,.167);
        static const float3 Lapis=float3(.036,.116,.445);
        static const float3 Pearl=float3(1.04,.92,.754);

        float Band(float d, float width, float aa)
        {
            return 1-smoothstep(width-aa,width+aa,abs(d));
        }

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

        // Soft blue shade, warm white tops. Anchor the mist to the terrace in world space.
        float3 Mist(float3 c, float3 p)
        {
            float d=max(abs(p.x),abs(p.z))-50;
            float drift=Noise((p.xz-_Suncrest.z*float2(1.7,.67))*.067);
            float low=1-smoothstep(-3,1+drift*4,p.y);
            float haze=.082*smoothstep(0,17,d)+.48*smoothstep(26,113,d);
            haze+=low*(.16+.31*drift)*smoothstep(0,14,d);
            return lerp(c,lerp(float3(.186,.326,.766),float3(.904,.709,.654),drift),min(.8,haze));
        }
        ENDHLSL
        Pass
        {
            Name "Crown above the clouds"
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
            #include "Assets/CrowdPunch/Shaders/Cel/CourtBoundary.hlsl"
            float4 _CourtPaint, _Spires[12];
            int _SpireCount;

            float3 Dawn(float3 ray)
            {
                float t=_Suncrest.z;
                float3 sun=normalize(float3(-.54,.331,1));
                float disc=length(ray-sun);
                float3 sky=lerp(float3(1.45,.651,.296),float3(.117,.468,.98),smoothstep(.024,.264,ray.y));
                sky=lerp(sky,float3(.019,.079,.477),smoothstep(.21,.60,ray.y));
                // Cylindrical rows of scalloped cloud tops wrap continuously around the palace.
                float az=atan2(ray.z,ray.x+1e-6)*.15915494;
                for (int i=0;i<2;i++)
                {
                    float u=az*(i==0?31:21)+t*(.045+i*.026);
                    float v=.142+.065*sin(az*31.416+.06*t)+.042*cos(az*56.549-t*.14)-.09*i;
                    float lobe=sqrt(saturate(1-3.98*pow(abs(frac(u)-.5),2)));
                    float y=ray.y-v-(.037+.036*i)*lobe;
                    float3 bank=lerp(float3(.304,.459,.872),float3(1.46,1.16,.83),smoothstep(-.09,-.004,y));
                    sky=lerp(sky,bank,1-smoothstep(-.002,.002,y));
                }
                float shafts=pow(saturate(.5+.5*cos(az*106.814+.38*t)),8);
                sky+=float3(.15,.128,.081)*shafts*(1-smoothstep(.12,.58,ray.y));
                return sky+float3(.94,.508,.129)*exp2(-disc*9)+SCENERY_LIGHT(float3(1.5,1.2,.65), 1.63)*(1-smoothstep(.081,.085,disc));
            }

            // The same wing-and-star inlay on the inner coping and the outer row of marble.
            float3 Wings(float x, float y, float aa)
            {
                float u=abs(frac(x*.1+.5)-.5)*10;
                float3 c=lerp(Lapis*.57,Lapis*1.6,saturate(y*.6+.56));
                c=lerp(c,Gold,Band(abs(y)-.844,.058,aa));
                float star=sqrt(u*.85)+sqrt(abs(y)*.99);
                float wing=Band(y+.35-.23*u,.087,aa)*smoothstep(.71,.95,u)*(1-smoothstep(3.43,3.8,u));
                wing+=Band(y+.77-.23*u,.058,aa)*smoothstep(1.12,1.37,u)*(1-smoothstep(2.48,2.78,u));
                return lerp(c,Gold,saturate(wing+1-smoothstep(.86-aa,.86+aa,star)));
            }

            float3 Marble(float3 c, float2 p, float edge, float along, float aa)
            {
                if (_CourtPaint.x>0)
                {
                    float2 uv=(p-_Suncrest.z*float2(1.78,.74))*.038;
                    float roll=Noise(uv)+.24*Noise(uv*2.35);
                    float shade=.54*smoothstep(.49,.81,roll)+.72*(1-smoothstep(1,14,edge));
                    float3 ivory=c*float3(1.19,1.04,.91)+float3(.329,.248,.135);
                    float3 blue=c*float3(.57,.799,1.13)+float3(.095,.135,.283);
                    c=lerp(ivory,blue,saturate(shade));
                }
                if (_CourtPaint.y>0)
                {
                    float2 cell=(p+2.5)*.2;
                    float2 gap=abs(frac(cell)-.5)*5;
                    float2 d=2.5-gap;
                    float bevel=min(min(d.x,d.y),(.7071*(d.x+d.y-.44)));
                    c*=.976+.049*Hash(floor(cell));
                    float detail=1-smoothstep(.066,.159,aa);
                    c*=1-.216*Band(bevel,.038,aa)*detail;
                    c+=float3(.102,.092,.071)*Band(bevel-.103,.035,aa)*detail;
                    float cut=d.x+d.y;
                    c=lerp(c,c*float3(.55,.68,.83),detail*(1-smoothstep(.37-aa,.37+aa,cut)));
                    c=lerp(c,Gold,.52*detail*(1-smoothstep(.215-aa,.215+aa,cut)));
                }
                if (_CourtPaint.z>0 && edge<3)
                {
                    float h=(edge-1.305)*1.03;
                    c=lerp(c,Wings(along,h,aa),.71*Band(h,1,aa));
                    c=lerp(c,Gold,.68*Band(edge-2.56,.058,aa));
                }
                return c;
            }

            float3 Masonry(float3 c,float3 p,float edge,float along,float aa)
            {
                if (edge<.03)
                {
                    float h=(p.y+.23)*1.59;
                    float3 wall=lerp(float3(.25,.36,.63)+c,Pearl*.79+c,smoothstep(.44,.55,p.y));
                    wall=lerp(wall,Wings(along,h,aa),Band(h,1,aa));
                    return lerp(wall,Gold,Band(p.y-.556,.048,aa));
                }
                // The four rock islands are the only fixed cover. Leave anchor hardware intact.
                float2 d=min(abs(p.xz-float2(12,-43)),abs(p.xz-float2(0,43)));
                float2 s=abs(abs(p.xz)-float2(42,0));
                if (p.y>1.46 || min(max(d.x,d.y),max(s.x,s.y))>2.56) return c;
                float cut=p.y+.14*sin(p.x*1.7+p.z)+.06*cos(p.z*2.53);
                float3 stone=lerp(c*1.36+float3(.034,.088,.206),c*1.83+float3(.30,.291,.312),smoothstep(.30,.37,cut));
                return lerp(stone,Gold,.71*Band(cut-.116,.037,aa));
            }

            float3 Palace(float3 c,float3 p,float aa)
            {
                float2 pos=abs(p.xz);
                float r=max(pos.x,pos.y);
                float u=min(pos.x,pos.y);
                float y=p.y;
                float3 alabaster=c*float3(1.38,1.23,1.12)+float3(.203,.165,.141);
                if (y< -1.11 && r<74.1)
                    return lerp(float3(.293,.413,.72),Pearl*.74,smoothstep(51,62,r))+.33*c;

                // Tower locations and spire heights come from the scene, including the corner towers.
                if (r>61.8 && r<91)
                {
                    for (int i=0;i<_SpireCount;i++)
                    {
                        float4 roof=_Spires[i];
                        float2 q=abs(p.xz-roof.xy);
                        float face=max(q.x,q.y);
                        if (face>4.06) continue;
                        float x=min(q.x,q.y);
                        float h=y-roof.z;
                        if (h>6.94 || (h>-.613 && h<.04)) return Gold;
                        if (h>=0)
                        {
                            float rib=Band(face-x,.162,aa);
                            float tile=Band(frac(h*.49)-.5,.04,aa*.44);
                            return lerp(Lapis*(.47+.151*h)+.26*c+tile*.061,Gold,rib);
                        }
                        float lancet=abs(x-1.42)+max(0,h+3.45)*.53;
                        float pane=Band(lancet,.59,aa)*smoothstep(-8.1,-7.95,h);
                        float3 trim=lerp(alabaster,Gold,Band(h+1.54,.18,aa)+Band(h+8.41,.147,aa));
                        trim=lerp(trim,Lapis*.46,pane);
                        return lerp(trim,float3(.165,.486,1.06),Band(lancet,.366,aa)*smoothstep(-7.71,-7.51,h));
                    }
                }
                if (r<71 && u<59.2)
                {
                    float x=abs(frac(u*.1+.5)-.5)*10;
                    if (y>=7.82) return lerp(Lapis*1.17+.31*c,Gold,Band(y-8.42,.105,aa));
                    if (r<62.48 && u<52)
                    {
                        if (y>7.23 || y<-.48) return Gold*.84;
                        float groove=Band(x-.59,.061,aa);
                        return lerp(alabaster,alabaster*.67,groove);
                    }
                    float3 wall=c*.57+float3(.069,.092,.226);
                    if (r>67.88 && r<68.21 && x<2.44 && u<53)
                    {
                        float h=y-3.3;
                        float3 pane=lerp(Lapis*.23,float3(.046,.313,.668),saturate(.61+h*.21));
                        float glint=Band(h-.67*x+.84,.24,aa)+Band(h-.67*x+.31,.068,aa);
                        return pane+glint*SCENERY_LIGHT(float3(.064,.087,.139), 2.1);
                    }
                    return lerp(wall,Lapis,Band(y-.035,.365,aa));
                }
                if (r<92 && u<32)
                {
                    if (p.z<0 && pos.y>pos.x) return y>20.96?Gold:Lapis+c*.67;
                    if ((p.z>74 && y>17.82) || (p.x< -73 && y>15.82)) return Lapis+.67*c;
                    float a=abs(frac(u*.20+.5)-.5)*5;
                    float arch=a+.68*max(0,y-13.28);
                    float3 wall=lerp(alabaster,Lapis*.62,Band(arch,1.16,aa)*smoothstep(8.82,9.12,y));
                    return lerp(wall,Gold,Band(arch-1.25,.092,aa)*smoothstep(8.79,9.12,y));
                }
                if (r>155 && r<189 && u<58) return c+float3(.109,.192,.36);
                // Keep the original three-dimensional cloud banks and roll bands of light over them.
                float billow=Noise((p.xz-_Suncrest.z*float2(1.4,.61))*.067);
                float lift=y+6*billow;
                float3 cloud=lerp(float3(.168,.336,.733),float3(.666,.826,1.23),smoothstep(.2,1.1,lift));
                return lerp(cloud,float3(1.5,1.18,.896),smoothstep(8.2,9.2,lift));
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
                float aa=clamp(depth/_ScaledScreenParams.y*1.13,.01,.34);
                float along;
                float edge=Boundary(p.xz,along);
                float3 c=source.rgb;
                if (depth>=.999*_ProjectionParams.z)
                {
                    if (_Suncrest.x>0) c=Dawn(normalize(p-_WorldSpaceCameraPos));
                }
                else if (edge< -1.51)
                {
                    if (_Suncrest.x>0) c=Mist(Palace(c,p,aa),p);
                }
                else if (edge>0 && abs(p.y+1)<.021)
                    c=Marble(c,p.xz,edge,along,aa);
                else if (_CourtPaint.w>0 && p.y>=-1.03)
                    c=Masonry(c,p,edge,along,aa);
                return half4(lerp(source.rgb,c,_Suncrest.y),source.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Star gallery"
            ZTest LEqual ZWrite On Cull Back Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Swing
            #pragma fragment Pigment
            #include_with_pragmas "Assets/CrowdPunch/Shaders/Cel/SceneryHighlights.hlsl"
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"
            struct Vertex { float3 position : POSITION; float4 data : TEXCOORD0; };
            struct Surface { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; float4 data : TEXCOORD1; };

            Surface Swing(Vertex v)
            {
                Surface o;
                float3 p=v.position;
                if (v.data.w>0)
                {
                    float3 pivot=v.data.xyz;
                    float phase=dot(pivot.xz,float2(.17,.254));
                    float t=_Suncrest.z;
                    float s,c;
                    sincos(.168*sin(t*2.35+phase)+.051*sin(t*3.13+phase),s,c);
                    float2 dir=abs(pivot.z)>abs(pivot.x)?float2(1,0):float2(0,1);
                    float x=dot(p.xz-pivot.xz,dir);
                    float h=p.y-pivot.y;
                    p.xz+=dir*((c-1)*x-s*h);
                    p.y=pivot.y+c*h+s*x;
                }
                o.world=p;
                o.clipPos=TransformWorldToHClip(p);
                o.data=v.data;
                return o;
            }

            half4 Pigment(Surface i) : SV_Target
            {
                float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
                float aa=clamp(fwidth(i.data.y),.016,.26);
                ClipCameraSideScenery(i.world,i.clipPos.xy,1);
                float key=dot(n,float3(-.69,.55,-.46));
                float3 c;
                if (i.data.w>0)
                    c=SCENERY_LIGHT(Gold, 1 + .32 * step(.47,key))*(.58+.46*step(-.28,key)+.87*step(.47,key));
                else
                {
                    float lip=Band(i.data.y-.224,.077,aa);
                    float stone=Band(i.data.x,.384,aa);
                    c=lerp(float3(.325,.42,.71),Pearl,smoothstep(-.88,-.22,n.y));
                    c=lerp(c,Lapis,Band(i.data.y,.15,aa));
                    c=lerp(c,Gold,saturate(lip+stone));
                }
                if (_Suncrest.x>0) c=Mist(c,i.world);
                return half4(c,_Suncrest.y);
            }
            ENDHLSL
        }
    }
}
