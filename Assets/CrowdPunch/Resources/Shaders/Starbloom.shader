Shader "Hidden/CrowdPunch/ArtLab/Starbloom"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 _Garden; // sky, preview blend, animation clock
        ENDHLSL
        Pass
        {
            Name "Observatory"
            Stencil { Ref 4 ReadMask 4 WriteMask 0 Comp NotEqual Pass Keep }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _Court; // center xz, segment count, round wall radius
            float4 _Segments[12]; // start and delta in world XZ
            float4 _Domes[4], _Galleries[5], _Landmarks;
            float4 _Stone; // sunset, paving, border, carved stone

            float Boundary(float2 p, out float along)
            {
                float2 local = p-_Court.xy;
                if (_Court.w > 0)
                {
                    // The boss runs on the wider disk beyond the 64 tangent wall panels.
                    float angle = atan2(local.y,local.x+1e-6);
                    float panel = 6.2831853/64;
                    along = angle*(24*5/6.2831853);
                    return _Court.w-length(local)*cos(angle-round(angle/panel)*panel);
                }
                float nearest = 1e10, side = 1;
                along = 0;
                // Clamp to the segment ends so the two indented walls in 37 do not
                // extend their paint across the opposite half of the floor.
                for (int i=0; i<(int)_Court.z; i++)
                {
                    float4 edge = _Segments[i];
                    float2 rel = p-edge.xy;
                    float invLength = rsqrt(dot(edge.zw,edge.zw));
                    float2 tangent = edge.zw*invLength;
                    float2 delta = rel-edge.zw*saturate(dot(rel,tangent)*invLength);
                    float dist = dot(delta,delta);
                    if (dist<nearest)
                    {
                        nearest = dist;
                        side = dot(rel,float2(-tangent.y,tangent.x))<0 ? -1 : 1;
                        along = dot(local,tangent);
                    }
                }
                return side*sqrt(nearest);
            }

            float Hash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
                h += dot(h,h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = smoothstep(0,1,frac(p));
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                    lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }

            float Band(float d, float width, float aa)
            {
                return 1-smoothstep(width-aa,width+aa,abs(d));
            }

            float Star(float2 q, float radius, float aa)
            {
                q = abs(q);
                return Band(max(q.x,q.y)+2.7*min(q.x,q.y),radius,aa*2);
            }

            float3 Twilight(float3 ray)
            {
                float3 sky = lerp(float3(1,.405,.202),float3(.163,.096,.433),smoothstep(.025,.35,ray.y));
                sky = lerp(sky,float3(.027,.034,.17),smoothstep(.24,.62,ray.y));
                float2 uv = ray.xz / (1.13 + ray.y);
                float2 drift = uv*9 + float2(.015,0)*_Garden.z;
                float cloud = Noise(drift) + .21*Noise(drift*3.1);
                sky += float3(.22,.094,.09)*smoothstep(.59,.62,cloud)*(1-smoothstep(.12,.48,ray.y));
                float2 cell = uv*22;
                float2 jitter = float2(Hash(floor(cell)),Hash(floor(cell)+7));
                float star = Star(frac(cell)-.2-.6*jitter,.047+.102*jitter.y,.028);
                return sky + float3(.96,.75,.45)*star*step(.74,Hash(floor(cell)-3))*smoothstep(.095,.27,ray.y);
            }

            float3 Court(float3 c, float2 p, float edge, float along, float aa)
            {
                if (_Stone.x > 0)
                {
                    float2 drift = float2(.81*p.x+.58*p.y,.81*p.y-.58*p.x) - float2(.7,.19)*_Garden.z;
                    float cloud = Noise(drift*float2(.048,.089)) + .19*Noise(drift*.17);
                    float shade = max(1-smoothstep(1,14,edge),.92*smoothstep(.56,.72,cloud));
                    c *= lerp(float3(1.66,1.19,1.43),float3(.51,.56,1.69),shade);
                    c += lerp(float3(.076,.03,.046),float3(.044,.045,.133),shade);
                    c += float3(.115,.073,.043)*Band(cloud-.565,.022,.054)*(1-shade);
                }
                if (_Stone.y > 0)
                {
                    float2 cell = p/float2(6,4);
                    cell.x += frac(.5*floor(cell.y));
                    float2 local = (frac(cell)-.5)*float2(6,4);
                    float2 d = float2(3,2)-abs(local);
                    float chip = Noise(p*2.7);
                    float joint = min(min(d.x,d.y),.71*(d.x+d.y-.57))+.086*(chip-.5);
                    float lip = d.x < d.y ? step(local.x,0) : step(0,local.y);
                    c *= lerp(float3(.9,.925,.99),float3(1.07,1.04,1.02),Hash(floor(cell)));
                    c *= 1+.044*(chip-.5) + (.23*lip*Band(joint-.154,.064,aa)
                        -.34*Band(joint,.061,aa))*(1-smoothstep(.08,.27,aa));
                    // Set small gilt keys into the triangular gaps at each staggered joint.
                    float key = Band(d.x+d.y,.44,aa);
                    c = lerp(c,c*float3(.38,.47,.71),key*.87);
                    c += float3(.29,.176,.052)*Band(d.x+d.y,.25,aa);
                }
                if (_Stone.z > 0 && edge < 3.3)
                {
                    float x = 5*(frac(along*.2+.5)-.5);
                    float y = edge-1.42;
                    float enamel = Band(y,1.05,aa);
                    float trim = Band(abs(y)-.96,.053,aa) + Band(y-1.4,.046,aa);
                    float emblem = Star(float2(x*.71,y),.74,aa) + Band(abs(x)-1.81,.48,aa)*Band(y,.05,aa);
                    c = lerp(c,c*float3(.24,.34,.69)+float3(.027,.039,.096),enamel*.94);
                    c = lerp(c,c*.38+float3(.81,.46,.115),saturate(trim+emblem)*.87);
                }
                return c;
            }

            float3 Stone(float3 c, float3 p, float edge, float along, float aa)
            {
                float value = dot(c,float3(.21,.72,.07));
                if (edge < .035)
                {
                    float x = 5*(frac(along*.2+.5)-.5);
                    float y = p.y-.22;
                    float seam = Band(abs(x)-2.5,.063,aa);
                    float3 tile = c*float3(.35,.52,1.15)+float3(.023,.026,.076);
                    tile *= 1-.34*seam+.22*Band(x+2.34,.039,aa);
                    tile *= .72+.28*smoothstep(-1,-.28,p.y);
                    tile = lerp(tile,c*float3(1.83,1.57,1.35),smoothstep(.56,.59,y));
                    float gold = Band(y-.49,.069,aa)+Band(y+.56,.047,aa)+Star(float2(x*.74,y),.402,aa);
                    return lerp(tile,c*.64+float3(.73,.41,.094),saturate(gold));
                }
                // Leave low signal tiles and saturated gameplay paint alone.
                float chroma = max(c.r,max(c.g,c.b))/max(.002,min(c.r,min(c.g,c.b)));
                float rock = smoothstep(-.92,-.72,p.y)*(1-smoothstep(1.74,2.4,chroma));
                float vein = p.y+.165*sin(p.x*1.25+p.z*.68)+.08*sin(p.z*2.5);
                float3 shade = c*float3(.42,.51,1.28)+float3(.023,.03,.067);
                float3 top = c*float3(1.57,1.06,1.04)+float3(.061,.028,.05);
                float3 paint = lerp(shade,top,smoothstep(.22,.32,value));
                paint *= .73+.27*smoothstep(-1,-.27,p.y)+.11*smoothstep(.65,.71,Noise(p.xz*.78));
                paint += float3(.49,.26,.049)*Band(vein-.07,.069,aa);
                return lerp(c,paint,rock);
            }

            float3 Planetarium(float3 c, float3 p, float3 center, float aa)
            {
                float2 q = p.xz-center.xz;
                float h = p.y-center.y;
                if (dot(q,q)>23 || h>4.72) return c;
                float meridian = atan2(q.y,q.x)*1.90986;
                float arc = abs(frac(meridian+.5)-.5);
                float3 brass = float3(.85,.393,.068);
                if (h>-.025)
                {
                    float3 dome = c*float3(.072,.84,1.46)+float3(.013,.072,.089);
                    float rib = Band(arc,.038,aa*.5)+Band(h,.21,aa)+smoothstep(4.4,4.52,h);
                    return lerp(dome,brass+.27*c,saturate(rib));
                }
                float3 stone = c*float3(1.08,.94,1.18);
                float2 window = float2(arc*2.08,max(0,h+1.79));
                float pane = length(window);
                float arch = smoothstep(-3.17,-3.11,h);
                stone = lerp(stone,float3(.046,.039,.122),arch*Band(pane,.57,aa));
                float glass = Band(pane,.36,aa)*smoothstep(-2.97,-2.89,h);
                stone = lerp(stone,float3(1.23,.59,.19),glass);
                return lerp(stone,brass+.24*c,saturate(Band(h+.49,.122,aa)+Band(h+3.26,.084,aa)));
            }

            float3 Garden(float3 c, float3 p, float outside, float aa)
            {
                float value = dot(c,float3(.21,.72,.07));
                float3 paint = max(0,lerp(value.xxx,c,1.63));
                paint *= lerp(float3(.62,.67,1.72),float3(1.87,1.26,1.03),smoothstep(.12,.39,value));
                paint += float3(.029,.021,.078);
                float green = smoothstep(.013,.079,c.g-c.r);
                paint = lerp(paint,c*float3(.32,1.43,1.48)+float3(.017,.046,.071),green);

                if (p.y>3)
                    for (int d=0; d<(int)_Landmarks.x; d++)
                        paint = Planetarium(paint,p,_Domes[d].xyz,aa);
                if (p.y>4.36 && p.y<6.26)
                for (int g=0; g<(int)_Landmarks.y; g++)
                {
                    float4 gallery = _Galleries[g];
                    float2 q = p.xz-gallery.xy;
                    if (gallery.z < 0) q = q.yx;
                    if (abs(q.x)>abs(gallery.z)+.02 || abs(q.y)>2.2) continue;
                    float x = abs(frac(q.x/5.7+gallery.w)-.5)*5.7;
                    float y = p.y-5.39;
                    float3 trim = paint*float3(.19,.32,.71)+float3(.013,.036,.088);
                    float gilt = Band(p.y-6.1,.155,aa)+Band(y+.35,.046,aa);
                    gilt += Band(abs(x-1.42)+abs(y)*2.65-1.36,.091,aa);
                    paint = lerp(paint,trim,smoothstep(4.62,4.73,p.y));
                    paint = lerp(paint,float3(.83,.434,.108),saturate(gilt)*.89);
                    break;
                }
                float mist = Noise((p.xz-float2(.54,.22)*_Garden.z)*.118);
                float low = (1-smoothstep(.17,3.2+1.38*mist,p.y))*smoothstep(1.55,7,outside);
                float3 horizon = lerp(float3(.155,.103,.38),float3(.65,.232,.289),smoothstep(2,18,p.y));
                paint = lerp(paint,horizon,.94*smoothstep(24,49,outside));
                return lerp(paint,lerp(float3(.085,.29,.43),float3(.38,.84,.63),mist),low*.94);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv);
                float z = SampleSceneDepth(uv);
                float depth = LinearEyeDepth(z,_ZBufferParams);
                #if !UNITY_REVERSED_Z
                    z = lerp(UNITY_NEAR_CLIP_VALUE,1,z);
                #endif
                float3 p = ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
                float3 c = source.rgb;
                float along;
                float edge = Boundary(p.xz,along);
                float aa = clamp(depth/_ScaledScreenParams.y*1.17,.012,.33);
                if (depth >= .999*_ProjectionParams.z)
                {
                    if (_Garden.x > 0) c = Twilight(normalize(p-_WorldSpaceCameraPos));
                }
                else if (edge < -1.51)
                {
                    if (_Garden.x > 0) c = Garden(c,p,-edge,aa);
                }
                else if (edge>0 && abs(p.y+1)<.024)
                    c = Court(c,p.xz,edge,along,aa);
                else if (_Stone.w > 0 && p.y>=-1.03)
                    c = Stone(c,p,edge,along,aa);
                return half4(lerp(source.rgb,c,_Garden.y),source.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Orreries"
            ZTest LEqual ZWrite On Cull Off Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Instrument
            #pragma fragment Enamel
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"
            struct Vertex { float3 position : POSITION; float4 pivot : TEXCOORD0; half4 color : COLOR; };
            struct Surface { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; half3 color : COLOR; };

            Surface Instrument(Vertex v)
            {
                Surface o;
                float3 p = v.position;
                if (v.pivot.w != 0)
                {
                    float s, c;
                    sincos(v.pivot.w*_Garden.z,s,c);
                    p.xz = v.pivot.xz + mul(float2x2(c,-s,s,c),p.xz-v.pivot.xz);
                }
                o.clipPos = TransformWorldToHClip(p);
                o.world = p;
                o.color = v.color.rgb;
                return o;
            }

            half4 Enamel(Surface i) : SV_Target
            {
                float3 n = normalize(cross(ddy(i.world),ddx(i.world)));
                float3 view = normalize(_WorldSpaceCameraPos-i.world);
                if (dot(n,view)<0) n = -n;
                ClipCameraSideScenery(i.world,i.clipPos.xy,1);
                float light = dot(n,float3(-.57,.76,-.31));
                float3 paint = i.color * lerp(float3(.43,.39,.69),float3(1.21,1.15,.94),smoothstep(-.06,.02,light));
                paint += float3(.46,.29,.12)*(step(.79,light)+.54*(1-smoothstep(.19,.33,dot(n,view))));
                return half4(paint,_Garden.y);
            }
            ENDHLSL
        }
    }
}
