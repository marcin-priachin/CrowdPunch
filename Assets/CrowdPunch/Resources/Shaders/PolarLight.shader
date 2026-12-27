Shader "Hidden/CrowdPunch/PolarLight"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/CrowdPunch/Shaders/Cel/CourtBoundary.hlsl"
        float4 _Polar; // atmosphere, blend, scaled clock, prisms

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

        float Band(float d, float width, float aa)
        {
            return 1-smoothstep(width-aa,width+aa,abs(d));
        }

        // Cold air flows laterally at the foot of the walls. The same veil covers the moving gems.
        float3 Veil(float3 c, float3 p, float outside)
        {
            float2 uv=(p.xz-float2(.91,.26)*_Polar.z)*float2(.057,.092);
            float drift=Noise(uv)+.23*Noise(uv*2.7);
            float bank=1-smoothstep(-1.6,1.3+drift*4.4,p.y);
            float density=.11*smoothstep(1.51,14,outside)+.325*smoothstep(21,83,outside);
            density+=bank*(.13+.32*smoothstep(.35,.91,drift))*smoothstep(1.55,9,outside);
            float3 mist=lerp(float3(.226,.436,.758),float3(.405,.854,.962),drift*.85);
            mist=lerp(mist,float3(.296,.21,.58),smoothstep(4,27,p.y));
            return lerp(c,mist,min(.88,density));
        }
        ENDHLSL
        Pass
        {
            Name "Shifting Front"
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
            float4 _CourtPaint, _Sites, _Gates[25], _Towers[3], _Spires[2];
            float4 _VaultHalf, _Rocks[9];
            int _RockCount;
            static const float3 Brass=float3(.99,.52,.153);
            static const float3 Lamp=SCENERY_LIGHT(float3(1.65,.673,.147), 1.29);

            float3 Curtain(float u, float v)
            {
                float t=_Polar.z;
                float wave=.11*sin(1.9*u+.34*t)+.042*sin(4.3*u-.49*t);
                float y=v-wave;
                float ray=Noise(float2(u*19+.98*t,.15*t));
                float glow=smoothstep(-.03,.024,y)*(1-smoothstep(.024,.27+.19*ray,y));
                float3 silk=lerp(float3(.098,.93,.668),float3(.478,.106,.855),smoothstep(.01,.29,y));
                return SCENERY_LIGHT(silk, 1 + .65 * glow * ray)*(glow*(.42+.41*ray)+.21*Band(y-.017,.011,.014));
            }

            float3 Sky(float3 ray)
            {
                float3 c=lerp(float3(.581,.219,.31),float3(.117,.056,.335),smoothstep(.062,.32,ray.y));
                c=lerp(c,float3(.012,.036,.145),smoothstep(.3,.66,ray.y));
                float2 q=ray.xz/(1+ray.y);
                float2 cell=q*41;
                float2 pos=.23+.54*float2(Hash(floor(cell)),Hash(floor(cell)+7));
                float star=Band(length(frac(cell)-pos),.047,.042)*step(.82,Hash(floor(cell)-3));
                c+=star*SCENERY_LIGHT(float3(.81,1,1), 1.52)*smoothstep(.21,.5,ray.y);
                float u=atan2(ray.x,ray.z)*3.14;
                c+=Curtain(u,ray.y-.21);
                c+=Curtain(u*1.6-2,ray.y-.44)*.42;
                return c;
            }

            // Loose, curved bands play across the ice without changing the combat silhouettes.
            float3 Reflection(float3 c, float2 p, float edge)
            {
                float t=_Polar.z;
                float u=p.x*.114+p.y*.054;
                float v=p.y*.093-p.x*.035+.63*sin(u+.29*t)+.21*sin(u*1.83-.25*t);
                float streak=abs(frac(v*.216+.034*t)-.5);
                float sweep=1-smoothstep(.081,.32,streak);
                float3 body=c*float3(1.07,1.36,1.77)+float3(.055,.122,.179);
                float3 shade=c*float3(.712,.79,1.42)+float3(.044,.045,.136);
                c=lerp(shade,body,smoothstep(.4,12,edge)*(.81+.19*sin(u*.81+.136*t)));
                float3 pool=float3(.009,.17,.109)*sweep+float3(.088,.009,.069)*(1-sweep);
                c+=pool*(.77+.23*sin(u+v))+.028*Band(streak-.136,.016,.026);
                return c;
            }

            float3 Ice(float3 c, float2 p, float aa)
            {
                // Octagonal blocks meet at small blue ice inserts. Both layers share world-space seams.
                float2 cell=p/5.6;
                float2 local=(frac(cell)-.5)*5.6;
                float2 inset=2.8-abs(local);
                float corner=(inset.x+inset.y-.72)*.7071;
                float cut=min(min(inset.x,inset.y),abs(corner));
                float grain=Noise(p*2.6);
                cut+=.061*(grain-.5);
                float face=inset.x<inset.y ? local.x : local.y;
                if(abs(corner)<min(inset.x,inset.y)) face=(local.x+.62*local.y)*sign(corner);
                float sun=step(0,face);
                float fade=1-smoothstep(.075,.236,aa);
                float dye=Hash(floor(cell));
                float frost=abs(local.x*.61+local.y+.9*dye);
                c*=lerp(float3(.919,.958,1),float3(1.067,1.08,1.03),dye);
                c+=float3(.043,.056,.068)*(Band(frost,.33,.041)+Band(frost-.51,.049,.033))*(1-smoothstep(.042,.119,aa));
                c*=1+.031*(grain-.5)-.28*fade*step(corner,0);
                c*=1-fade*(.38*Band(cut,.054,aa)+.118*(1-sun)*Band(cut-.158,.093,aa));
                return c+float3(.123,.193,.209)*sun*fade*Band(cut-.14,.052,aa);
            }

            float3 Filigree(float along, float h, float aa)
            {
                float x=abs(frac(along*.2+.5)-.5)*2;
                float kite=1.98*x+abs(h);
                float wing=abs(h)-.52+abs(x-.49)*1.13;
                float3 metal=lerp(float3(.024,.05,.164),float3(.069,.167,.39),saturate(.6+h*.5));
                float ink=Band(wing,.059,aa)*step(.22,x)+Band(abs(h)-.879,.048,aa);
                metal=lerp(metal,float3(.46,.78,.955),saturate(ink));
                metal=lerp(metal,Brass,Band(kite,.725,aa));
                metal=lerp(metal,float3(.023,.177,.304),Band(kite,.516,aa));
                return lerp(metal,float3(.196,1.013,.938),Band(kite,.318,aa));
            }

            float3 FloorPaint(float3 c, float2 p, float edge, float along, float aa)
            {
                if (_CourtPaint.x>0) c=Reflection(c,p,edge);
                if (_CourtPaint.y>0) c=Ice(c,p,aa);
                if (_CourtPaint.z>0 && edge<3)
                {
                    float h=(edge-1.24)*1.13;
                    c=lerp(c,Filigree(along,h,aa),.76*Band(h,1,aa));
                    c=lerp(c,Brass,.73*Band(edge-2.399,.062,aa));
                }
                return c;
            }

            float3 Frost(float3 c, float3 p, float edge, float along, float aa)
            {
                if(edge<.035)
                {
                    float seam=abs(frac(along*.2)-.5)*5;
                    float3 trim=Filigree(along,(p.y+.136)*1.39,aa);
                    float3 cap=c*float3(1.52,1.86,1.9)+float3(.233,.362,.447);
                    trim=lerp(trim,cap,smoothstep(.48,.57,p.y));
                    return trim*(1-.37*Band(seam,.061,aa)+.182*Band(seam-.121,.038,aa));
                }
                float h=p.y+.142*sin(p.z*1.69+p.x)+.071*sin(p.x*3.13);
                float3 deep=c*float3(.51,.68,1.41)+float3(.027,.043,.114);
                float3 snow=c*float3(1.69,1.92,1.89)+float3(.211,.312,.437);
                float3 stone=lerp(deep,c*float3(.539,1.81,2.1)+float3(.009,.074,.134),smoothstep(.046,.124,c.g));
                stone+=float3(.041,.177,.202)*Band(h+.173,.038,aa);
                return lerp(stone,snow,smoothstep(.18,.28,h));
            }

            float2 Local(float2 p, float4 site)
            {
                float s,c;
                sincos(site.w,s,c);
                return mul(float2x2(c,-s,s,c),p-site.xy);
            }

            float3 Gate(float3 c, float3 p, float4 site, float aa)
            {
                float2 q=Local(p.xz,site);
                float width=site.z;
                float h=p.y+1.12;
                if (abs(q.x)>width*.834+.23 || q.y< -1.02 || q.y>width*.85) return c;
                float2 uv=float2(abs(q.x),h)/width;
                float arch=length(float2(uv.x,max(0,uv.y-.617)));
                float a=aa/width;
                if (arch>.5 || q.y<-.21)
                {
                    float3 trim=lerp(c*.83,Brass,Band(arch-.583,.014,a));
                    if (uv.x<.129 && uv.y>1.09) trim=Brass;
                    return trim;
                }
                // A gold lock cut into the recessed door, above the nearest gallery crown.
                float3 iron=float3(.017,.041,.127)+c*.3;
                float y=uv.y-.872;
                float lockDist=uv.x+abs(y)*.72;
                float linework=Band(arch-.455,.012,a)+Band(lockDist-.143,.014,a);
                iron=lerp(iron,Brass,saturate(linework));
                float shaft=Band(uv.x,.017,a)*step(y,-.19);
                float frost=Band(lockDist,.078,a)+shaft+Band(uv.x-.313,.016,a)*step(uv.y,.809);
                return lerp(iron,Lamp,saturate(frost))+.31*Lamp*exp2(-lockDist*8);
            }

            float3 Glacier(float3 c, float3 p, float outside)
            {
                float h=p.y+1.12;
                // Match ChapterSevenVaultAssets.CrystalMesh where the tall hexagonal spires
                // meet the glacier. The cap tapers over the upper 28 percent of each mesh.
                if (_Sites.z>0 && h<18.1)
                {
                    for (int i=0;i<(int)_Sites.z;i++)
                    {
                        float4 site=_Spires[i];
                        float2 q=abs(Local(p.xz,site));
                        float side=max(q.y,dot(q,float2(.8660254,.5)));
                        float radius=.19*site.z*saturate((1-h/site.z)/.28);
                        if (h<=site.z+.02 && abs(side-radius*.8660254)<.025)
                            return Veil(c*float3(.79,2.12,2.11)+float3(.045,.156,.195),p,outside);
                    }
                }
                float2 offset=p.xz-_Court.xy;
                float u=atan2(offset.x,offset.y)*(24/PI);
                float x=frac(u);
                float peak=14+Hash(floor(u).xx)*6;
                float ridge=lerp(peak,9,saturate(abs(x-.46)/(x<.46?.46:.54)));
                float sun=step(.46,x);
                float3 mountain=lerp(float3(.047,.058,.24),float3(.127,.237,.52),sun);
                float3 summit=lerp(float3(.32,.44,.84),float3(.97,.669,.727),sun);
                float iceLine=peak-4.4-abs(x-.46)*10+abs(frac(x*5)-.5)*3;
                mountain=lerp(mountain,summit,smoothstep(iceLine-.16,iceLine+.16,h));
                float3 sky=Sky(normalize(p-_WorldSpaceCameraPos));
                return lerp(Veil(mountain,p,outside),sky,smoothstep(ridge-.14,ridge+.14,h));
            }

            float3 Palace(float3 c, float3 p, float aa)
            {
                float h=p.y+1.12;
                float3 paint=c*float3(.641,.95,1.64)+float3(.018,.034,.113);
                if (p.y< -1.086)
                    return c*float3(.67,1.17,1.55)+float3(.092,.161,.273);
                float3 snow=c*float3(1.12,1.32,1.33)+float3(.226,.348,.389);
                // The two galleries meet at the corners. Only the inner faces have windows.
                float2 local=p.xz-_Court.xy;
                float2 margin=abs(local)-_VaultHalf.xy;
                if (margin.x<16.5 && margin.y<20)
                {
                    bool side=margin.y<10;
                    float face=side ? margin.x-12 : margin.y-16.5;
                    if (h>=(side?3.98:3.18) && face>-.26) return snow;
                    if (c.r>c.b*1.09) return Brass;
                    if (h>5.47 || (local.y<0 && !side && h>3.32)) return snow;
                    paint=c*float3(.39,.55,1.04)+float3(.016,.033,.097);
                    if (abs(face)<.05)
                    {
                        float along=side?local.y:local.x;
                        float x=abs(frac(along*.22+.5)-.5);
                        float slot=Band(x+max(0,h-2.16)*.24,.104,aa*.22)*smoothstep(.59,.82,h);
                        float3 window=lerp(float3(.051,.14,.302),Lamp,.59+.09*sin(.75*_Polar.z+floor(along*.22+.5)));
                        paint=lerp(paint,window,slot*(1-Band(h-1.61,.062,aa)));
                    }
                    return paint;
                }
                // Turquoise crystal facets catch the same moving light as the court.
                if (c.g>c.r*1.69)
                    paint=c*float3(.79,2.12,2.11)+float3(.045,.156,.195)*(.64+.36*sin(h*1.07+_Polar.z));
                // Side Door has 25 entrances. Reject far bays before computing arch details.
                for (int i=0;i<(int)_Sites.x;i++)
                {
                    float4 site=_Gates[i];
                    if (any(abs(p.xz-site.xy)>site.z*1.22)) continue;
                    paint=Gate(paint,p,site,aa);
                }
                for (int j=0;j<(int)_Sites.y;j++)
                {
                    float4 site=_Towers[j];
                    float2 q=abs(Local(p.xz,site));
                    if (max(q.x,q.y)>.39*site.z) continue;
                    float u=min(q.x,q.y)/site.z;
                    float y=h/site.z;
                    float a=aa/site.z;
                    float windows=Band(abs(u-.139)+max(0,y-.641)*.47,.049,a)*smoothstep(.27,.29,y);
                    float3 slate=c*float3(.491,.621,1.133)+float3(.029,.031,.102);
                    slate=lerp(slate,Lamp,windows*(1-Band(y-.527,.009,a)));
                    slate=lerp(slate,Brass,Band(y-.765,.02,a));
                    paint=lerp(slate,snow,smoothstep(.948,.976,y));
                }
                return paint;
            }

            // The final vault sits farther back than the near glacier. Keep the architecture
            // in front of the painted skyline, including on the long offset court in Side Door.
            bool Skyline(float3 p, float outside)
            {
                if (outside<=40 || p.y< -1.086) return false;
                for (int i=0;i<(int)_Sites.x;i++)
                {
                    float4 gate=_Gates[i];
                    if (any(abs(p.xz-gate.xy)>gate.z*1.22)) continue;
                    float2 q=Local(p.xz,gate);
                    if (abs(q.x)<gate.z*.834+.23 && q.y>=-1.02 && q.y<gate.z*.85 &&
                        p.y+1.12<gate.z*1.46) return false;
                }
                return true;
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
                    if (_Polar.x>0) c=Sky(normalize(p-_WorldSpaceCameraPos));
                }
                else if (edge< -1.51)
                {
                    if (_Polar.x>0)
                    {
                        if (Skyline(p,-edge)) c=Glacier(c,p,-edge);
                        else c=Veil(Palace(c,p,aa),p,-edge);
                    }
                }
                else if (edge>0 && abs(p.y+1)<.024)
                    c=FloorPaint(c,p.xz,edge,along,aa);
                else if (_CourtPaint.w>0 && p.y>=-1.03)
                {
                    if (edge<.035) c=Frost(c,p,edge,along,aa);
                    else if (p.y<1.46)
                    {
                        for (int i=0;i<_RockCount;i++)
                        {
                            float4 rock=_Rocks[i];
                            if (all(abs(p.xz-rock.xy)<rock.zw+.08))
                            {
                                c=Frost(c,p,edge,along,aa);
                                break;
                            }
                        }
                    }
                }
                return half4(lerp(source.rgb,c,_Polar.y),source.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Gallery prisms"
            ZTest LEqual ZWrite On Cull Back Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Spin
            #pragma fragment Gem
            #include_with_pragmas "Assets/CrowdPunch/Shaders/Cel/SceneryHighlights.hlsl"
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"
            struct Vertex { float3 position : POSITION; float4 motion : TEXCOORD0; half4 color : COLOR; };
            struct Surface { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; half4 color : COLOR; };

            Surface Spin(Vertex v)
            {
                Surface o;
                float3 p=v.position;
                float phase=v.motion.z;
                if(v.motion.w>0)
                {
                    float s,c;
                    sincos(_Polar.z*.73+phase,s,c);
                    p.xz+=mul(float2x2(c,s,-s,c),v.motion.xy)-v.motion.xy;
                    p.y+=.182*sin(_Polar.z*1.69+phase);
                }
                o.clipPos=TransformWorldToHClip(p);
                o.world=p;
                o.color=half4(v.color.rgb,v.motion.w);
                return o;
            }

            half4 Gem(Surface i) : SV_Target
            {
                float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
                float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                if (dot(n,eye)<0) n=-n;
                ClipCameraSideScenery(i.world,i.clipPos.xy,1);
                float key=dot(n,float3(-.57,.76,-.31));
                float3 c=i.color.rgb*(.55+.623*step(.145,key));
                if (i.color.a>.5)
                {
                    float glint=smoothstep(.86,.95,dot(n,normalize(eye+float3(-.42,.39,0))));
                    c+=SCENERY_LIGHT(float3(.37,.54,.697), 1.78)*glint+.186*step(dot(n,eye),.44);
                }
                float along;
                if (_Polar.x>0) c=Veil(c,i.world,-Boundary(i.world.xz,along));
                return half4(c,_Polar.y);
            }
            ENDHLSL
        }
    }
}
