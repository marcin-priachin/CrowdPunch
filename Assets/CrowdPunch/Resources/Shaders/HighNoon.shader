Shader "Hidden/CrowdPunch/ArtLab/HighNoon"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/CrowdPunch/Shaders/Cel/CourtBoundary.hlsl"
        float4 _Noon; // canyon, blend, scaled clock, windworks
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

        // Match the veil on scenery and moving parts. Anchor it to the canyon, not camera distance.
        float3 Dust(float3 c, float3 p, float outside)
        {
            float2 gust=p.xz-float2(2.4,.74)*_Noon.z;
            float drift=Noise(gust*float2(.055,.105))+.23*Noise(gust*.26);
            float sand=(1-smoothstep(-1.6,1+drift*4,p.y))*smoothstep(.41,.83,drift);
            float farBank=smoothstep(24,62,outside);
            float haze=saturate(.092*smoothstep(3,34,outside)+.37*farBank+.37*sand);
            float3 veil=lerp(float3(1,.594,.246),float3(.934,.43,.328),farBank);
            veil=lerp(veil,float3(.62,.42,.55),smoothstep(4,29,p.y));
            return lerp(c,veil,haze*smoothstep(1.51,7,outside));
        }
        ENDHLSL
        Pass
        {
            Name "Moving Batteries"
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
            float4 _CourtPaint, _Sites, _Towers[3], _Awnings[26];

            float Band(float d, float width, float aa)
            {
                return 1-smoothstep(width-aa,width+aa,abs(d));
            }

            float3 Sky(float3 ray)
            {
                float3 c=lerp(float3(1.24,.748,.392),float3(.064,.55,.872),smoothstep(.045,.327,ray.y));
                c=lerp(c,float3(.038,.242,.578),smoothstep(.31,.77,ray.y));
                float r=length(ray-normalize(float3(-.368,.327,1)));
                c+=float3(.446,.178,.035)*exp2(-r*r*24);
                c=lerp(c,SCENERY_LIGHT(float3(2,1.77,.92), 1.58),Band(r,.083,.002));
                float2 uv=ray.xz/(ray.y+.09)*float2(1.75,4)-float2(.061,.019)*_Noon.z;
                float streak=Noise(uv)+.24*Noise(uv*2.7);
                float cloud=smoothstep(.72,.76,streak)*Band(ray.y-.381,.16,.065);
                return lerp(c,float3(1,.906,.707),.63*cloud);
            }

            // The edging borrows the stepped weave and dye of the canvas roofs.
            float3 Weave(float along, float h, float aa)
            {
                float x=abs(frac(along*.2+.5)-.5)*2;
                float chevron=abs(h-(x-.5)*1.13);
                float3 yarn=lerp(float3(.025,.069,.151),float3(.038,.255,.388),step(.0,h-(x-.5)*1.13));
                float ivory=Band(chevron,.086,aa)+Band(abs(h)-.88,.059,aa);
                yarn=lerp(yarn,float3(.993,.712,.36),saturate(ivory));
                return lerp(yarn,float3(.867,.212,.064),Band(abs(x-.5)+abs(h-.46)*.51,.145,aa));
            }

            float3 Court(float3 c, float2 p, float edge, float along, float aa)
            {
                if (_CourtPaint.x>0)
                {
                    float2 uv=(p-float2(1.06,.31)*_Noon.z)*float2(.034,.065);
                    float cloud=Noise(uv)+.24*Noise(uv*2.8);
                    float shade=.57*smoothstep(.61,.79,cloud)+.63*(1-smoothstep(1,9,edge));
                    float3 chalk=c*float3(1.23,1.37,1.61)+float3(.072,.093,.132);
                    float3 blue=c*float3(.53,.87,1.38)+float3(.024,.068,.126);
                    c=lerp(chalk,blue,saturate(shade));
                    c+=float3(.043,.029,.012)*Band(cloud-.61,.016,.027);
                }
                if (_CourtPaint.y>0)
                {
                    float2 scale=float2(6.6,4.2);
                    float2 cell=p/scale;
                    cell.x+=.45*floor(cell.y);
                    float2 q=(frac(cell)-.5)*scale;
                    float2 inset=scale*.5-abs(q);
                    float grain=Noise(p*2.28);
                    float variation=Hash(floor(cell));
                    float corner=.12+.54*Hash(floor(cell)+sign(q));
                    float cut=min(min(inset.x,inset.y),.71*(inset.x+inset.y-corner))+.129*(grain-.5);
                    float sun=inset.x<inset.y ? step(0,q.x) : step(0,q.y);
                    float fade=1-smoothstep(.058,.21,aa);
                    c*=lerp(float3(.91,.957,1.028),float3(1.089,1.039,.966),variation);
                    c*=1+.036*(grain-.5)-fade*(.36*Band(cut,.054,aa)+.12*(1-sun)*Band(cut-.147,.065,aa));
                    c+=float3(.129,.096,.065)*sun*fade*Band(cut-.142,.06,aa);
                }
                if (_CourtPaint.z>0 && edge<5)
                {
                    float sand=1-smoothstep(.22,3.8+1.1*Noise(p*.36),edge);
                    c=lerp(c,float3(.766,.365,.13),.79*sand);
                    float y=(edge-1.11)*1.37;
                    c=lerp(c,Weave(along,y,aa),.84*Band(y,1,aa));
                    c*=1-.24*Band(edge-2.19,.047,aa);
                }
                return c;
            }

            float3 Sandstone(float3 c, float3 p, float aa)
            {
                float h=p.y+.19*sin(p.x*1.25+p.z*.69)+.11*sin(p.z*2.04);
                float v=dot(c,float3(.38,.52,.1));
                float3 shade=float3(.094,.052,.098)+c*.64;
                float3 warm=c*float3(1.21,.763,.56)+float3(.108,.019,.016);
                float3 rock=lerp(shade,warm,smoothstep(.087,.174,v));
                rock+=float3(.107,.056,.021)*Band(h-.31,.098,aa);
                rock*=1-.206*Band(h+.23,.169,aa);
                return rock;
            }

            float3 Wall(float3 c, float3 p, float along, float aa)
            {
                float joint=abs(frac(along*.2)-.5)*5;
                float3 stone=c*float3(1.44,.912,.712)+float3(.168,.052,.034);
                float3 wall=lerp(stone,Weave(along,(p.y+.054)*2,aa),Band(p.y+.054,.51,aa));
                wall=lerp(wall,float3(.976,.58,.21),smoothstep(.64,.7,p.y));
                return wall*(1-.39*Band(joint,.052,aa)+.18*Band(joint-.115,.035,aa));
            }

            float2 Local(float2 p, float4 site)
            {
                float s,c;
                sincos(site.w,s,c);
                return mul(float2x2(c,-s,s,c),p-site.xy);
            }

            // A second, flat-topped ridge painted into the continuous rim. Angular
            // coordinates keep its strata connected around the four canyon corners.
            float3 Mesa(float3 p, float3 cliff, float aa)
            {
                float u=atan2(p.x-_Court.x,p.z-_Court.y)*(16/6.2831853);
                float seed=Hash(float2(floor(u),9));
                float x=frac(u)-.5;
                float width=.11+.17*seed;
                float slope=abs(x)-width+.005*p.y;
                float high=9+11*seed;
                float top=high-max(0,slope)*173;
                top=max(top,high*.67-max(0,slope-.095)*105);
                top=max(top,4.7+1.6*cos(u*6.2831853));
                float shade=lerp(smoothstep(-.02,.0,x+.077+.002*p.y),.58,smoothstep(.33,.48,abs(x)));
                float3 ridge=lerp(float3(.861,.188,.069),float3(.317,.063,.078),shade);
                ridge+=float3(.17,.067,.034)*Band(top-p.y,.57,aa);
                ridge*=.82+.24*step(.5,frac(p.y*.273+.034*sin(u*6.2831853)));
                return lerp(cliff*.77,ridge,smoothstep(-aa,aa,top-p.y));
            }

            float3 Outpost(float3 c, float3 p, float outside, float aa)
            {
                float3 paint=c*float3(1.69,1.274,.95)+float3(.056,.026,.037);
                if (p.y< -1.087)
                {
                    float2 sand=p.xz*float2(.18,.57);
                    float ripple=Noise(sand)+.29*Noise(sand*2);
                    paint+=float3(.154,.101,.037)*smoothstep(.64,.69,ripple);
                }
                else if (outside>21 && c.r>c.g*1.07)
                {
                    float2 q=p.xz*.093;
                    float h=p.y+1.54*Noise(q)+.73*sin(q.x+q.y);
                    float layers=frac(h*.152);
                    float light=smoothstep(.13,.41,c.r);
                    paint=lerp(float3(.263,.074,.115),float3(.917,.28,.095),light);
                    paint*=.784+.276*step(.42,layers)+.18*Band(layers-.32,.031,aa*.12);
                    paint+=float3(.133,.067,.039)*smoothstep(.84,.9,layers);
                    paint+=float3(.114,.077,.039)*Noise(q*.57);
                    if (outside>42) paint=lerp(paint,Mesa(p,paint,aa),smoothstep(42,46,outside));
                }
                else
                {
                    if (c.g>c.r*1.07) paint=c*float3(.88,1.97,1.87)+float3(.014,.028,.029);
                    paint+=float3(.125,.075,.016)*Band(p.y-2.827,.11,aa);
                }

                if (outside>20 && p.y> -1.087)
                {
                    for(int i=0;i<(int)_Sites.x;i++)
                    {
                        float4 site=_Towers[i];
                        float2 q=abs(Local(p.xz,site));
                        if (max(q.x,q.y)>site.z*.5+.51) continue;
                        float scale=3.92/site.z;
                        float x=min(q.x,q.y)*scale;
                        float h=(p.y+1.12)*scale;
                        float3 adobe=c*float3(1.84,1.37,1.09)+float3(.18,.038,.02);
                        float slit=Band(abs(x-.84)+max(h-5.8,0)*.43,.246,aa)*smoothstep(3.41,3.6,h);
                        paint=lerp(adobe,float3(.056,.038,.073),slit);
                        float belt=Band(h-2,.48,aa)+Band(h-13.84,.39,aa);
                        paint=lerp(paint,float3(.037,.193,.31),saturate(belt));
                        paint+=SCENERY_LIGHT(float3(.291,.187,.041), 1.51)*Band(h-2.54,.085,aa);
                    }
                }
                return paint;
            }

            float3 Canvas(float3 c, float3 p, float aa)
            {
                for (int i=0;i<(int)_Sites.y;i++)
                {
                    float4 site=_Awnings[i];
                    float2 q=Local(p.xz,site);
                    if (abs(q.x)>site.z*.5+.012 || abs(q.y)>1.16 || abs(p.y-1.97-.105*q.y)>.058) continue;
                    float u=(q.x/site.z+.5)*7;
                    float3 cloth=lerp(float3(.034,.345,.61),float3(1,.77,.39),step(1,fmod(u,2)));
                    return cloth*(1-.23*Band(frac(u+.5)-.5,.032,aa));
                }
                return c;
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
                    if (_Noon.x>0) c=Sky(normalize(p-_WorldSpaceCameraPos));
                }
                else if (edge< -1.51)
                {
                    if (_Noon.x>0) c=Outpost(c,p,-edge,aa);
                    if (_Noon.w>0 && abs(p.y-1.97)<.2) c=Canvas(c,p,aa);
                    if (_Noon.x>0) c=Dust(c,p,-edge);
                }
                else if (edge>0 && abs(p.y+1)<.024)
                    c=Court(c,p.xz,edge,along,aa);
                else if (_CourtPaint.w>0 && p.y>=-1.03)
                {
                    if (edge<.035) c=Wall(c,p,along,aa);
                    else
                    {
                        // Keep warm rock shadows in the same violet band as Moving Batteries.
                        // Leave blue armour, pale targets and slate shutters in their authored colours.
                        float warmth=c.r/max(.001,max(c.g,c.b));
                        float rock=smoothstep(.88,1.08,warmth)*(1-smoothstep(.3,.48,c.g));
                        c=lerp(c,Sandstone(c,p,aa),rock);
                    }
                }
                return half4(lerp(source.rgb,c,_Noon.y),source.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Wind pumps and awnings"
            ZTest LEqual ZWrite On Cull Off Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Wind
            #pragma fragment Paint
            #include_with_pragmas "Assets/CrowdPunch/Shaders/Cel/SceneryHighlights.hlsl"
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"
            struct Vertex { float3 position : POSITION; float4 motion : TEXCOORD0; half4 color : COLOR; };
            struct Surface { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; half3 color : COLOR; };

            Surface Wind(Vertex v)
            {
                Surface o;
                float3 p=v.position;
                float4 m=v.motion;
                if (m.w>0)
                {
                    float s,c,sy,cy;
                    sincos(m.w*(_Noon.z+.15*sin(_Noon.z*1.1)),s,c);
                    sincos(m.z,sy,cy);
                    float2 offset=mul(float2x2(c,s,-s,c),m.xy)-m.xy;
                    p+=float3(offset.x*cy,offset.y,-offset.x*sy);
                }
                if (m.w<0)
                {
                    float breeze=sin(3.21*_Noon.z-1.6*m.z)+.37*sin(5.18*_Noon.z-m.z);
                    p.xz+=m.xy*(.082+.092*breeze);
                    p.y+=.043*breeze;
                }
                o.clipPos=TransformWorldToHClip(p);
                o.world=p;
                o.color=v.color.rgb;
                return o;
            }

            half4 Paint(Surface i) : SV_Target
            {
                float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
                if (dot(n,_WorldSpaceCameraPos-i.world)<0) n=-n;
                ClipCameraSideScenery(i.world,i.clipPos.xy,1);
                float key=dot(n,float3(-.57,.76,-.31));
                float3 c=SCENERY_LIGHT(i.color, 1 + .19 * smoothstep(.6,.76,i.color.g) * smoothstep(.32,.68,key))*(.584+.53*step(.16,key));
                if (_Noon.x>0)
                {
                    float along;
                    c=Dust(c,i.world,-Boundary(i.world.xz,along));
                }
                return half4(c,_Noon.y);
            }
            ENDHLSL
        }
    }
}
