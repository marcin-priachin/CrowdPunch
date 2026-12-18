Shader "Hidden/CrowdPunch/ArtLab/JadeFalls"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 _Springs; // outlet x coordinates and water impact z
        float4 _Gorge; // haze, blend, preview clock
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

        float Band(float d, float halfWidth, float aa)
        {
            return 1-smoothstep(halfWidth-aa,halfWidth+aa,abs(d));
        }
        ENDHLSL
        Pass
        {
            Name "Quarry"
            Stencil { Ref 4 ReadMask 4 WriteMask 0 Comp NotEqual Pass Keep }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _Basin; // center and half size
            float4 _Arcade; // depth, spring line, outer arch offset, center x
            float4 _Court;
            float4 _CourtEdges[12];
            float4 _Stone; // lighting, slabs, inlay, carved walls

            // Signed distance to the clipped court, plus the nearest wall tangent.
            float EdgeDistance(float2 p, out float along)
            {
                float distance = 10000;
                float2 normal = 0;
                for (int i = 0; i < (int)_Court.z; i++)
                {
                    float4 plane = _CourtEdges[i];
                    float d = plane.z-dot(plane.xy,p);
                    normal = d < distance ? plane.xy : normal;
                    distance = min(distance,d);
                }
                along = dot(p-_Basin.xy,float2(-normal.y,normal.x));
                return distance;
            }

            // A sunrise between two peaks over three lines of running water.
            float3 Inlay(float3 color, float2 p, float aa, float edge, float along)
            {
                float scale = max(1,21/min(_Basin.z,_Basin.w));
                float radius = length(p)*scale;
                float pigment = 0, ochre = 0;
                if (radius < 8.6)
                {
                    p *= scale;
                    aa *= scale;
                    float angle = atan2(p.y,p.x+.0001);
                    float ray = abs(frac(angle*3.81972+.5)-.5);
                    float west = 1.95-1.11*abs(p.x+1.79);
                    float east = .76-1.05*abs(p.x-1.48);
                    float ridge = max(west,east);
                    float peak = smoothstep(-aa,aa,ridge-p.y)*smoothstep(-2.01-aa,-2.01+aa,p.y);
                    peak *= .52+.48*step(p.x,west>east ? -1.79 : 1.48);
                    float waves = p.y+.21*cos(p.x*1.95)+2.82;
                    float lines = Band(waves,.16,aa)+Band(waves+.92,.16,aa)+Band(waves+1.84,.16,aa);
                    pigment = (peak + lines)*smoothstep(0,.35,5.63-radius);
                    pigment += Band(radius-6.28,.19,aa)+Band(radius-8.06,.08,aa);
                    pigment += Band(radius-7.18,.38,aa)*smoothstep(.21,.32,ray);
                    float sun = length(p-float2(.77,2.38));
                    ochre = (1-smoothstep(1.76-aa,1.76+aa,sun))*smoothstep(.12,.22,p.y-ridge);
                    ochre += Band(radius-7.18,.35,aa)*(1-smoothstep(.04,.18,ray));
                }
                if (edge < 3.2)
                {
                    float diamond = abs(frac(along*.2+.5)-.5)*5 + abs(edge-1.48)*1.48;
                    pigment += Band(edge-1.48,.89,aa)*.72 + Band(edge-2.85,.075,aa);
                    ochre += Band(diamond-1.04,.12,aa)+Band(diamond,.31,aa);
                }
                float worn = .63+.25*Noise(p*float2(1.5,2.1));
                color = lerp(color,color*float3(.22,.74,.91)+float3(.007,.046,.048),saturate(pigment)*worn);
                return lerp(color,color*float3(1.44,.78,.34)+float3(.11,.062,.015),saturate(ochre)*worn);
            }

            float3 Basin(float3 color, float2 p, float edge, float aa, float along)
            {
                if (_Stone.x > 0)
                {
                    float2 drift = (p-float2(.94,.38)*_Gorge.z)*float2(.048,.074);
                    float cloud = Noise(drift)+.23*Noise(drift*2.9);
                    float shade = max(.81*smoothstep(.63,.77,cloud),1-smoothstep(1,min(16,.68*min(_Basin.z,_Basin.w)),edge));
                    color *= lerp(float3(1.56,1.29,.97),float3(.50,1.03,1.28),shade);
                    color += float3(.095,.06,.02)*Band(cloud-.62,.02,.066)*(1-shade);
                }
                if (_Stone.y > 0)
                {
                    // Follow the original staggered floor joints, broken up by worn edges.
                    float2 cell = p/float2(6,4);
                    cell.x += .5*fmod(abs(floor(cell.y)),2);
                    float2 local = (frac(cell)-.5)*float2(6,4);
                    float2 d = float2(3,2)-abs(local);
                    float tooth = Noise(p*2.4);
                    float seam = min(min(d.x,d.y),.72*(d.x+d.y-.28))+.108*(tooth-.5);
                    float lip = d.x < d.y ? step(local.x,0) : step(0,local.y);
                    color *= lerp(float3(.90,.95,.98),float3(1.08,1.05,1.04),Hash(floor(cell)));
                    color *= 1 + .055*(tooth-.5) + (.24*lip*Band(seam-.16,.062,aa)
                        - .32*Band(seam,.055,aa))*(1-smoothstep(.08,.26,aa));
                }
                if (_Stone.z > 0) color = Inlay(color,p-_Basin.xy,aa,edge,along);
                return color;
            }

            float3 Carving(float3 c, float3 p, float edge, float aa, float along)
            {
                float value = dot(c,float3(.21,.72,.07));
                if (edge < .035)
                {
                    float seam = abs(frac(along*.2+.5)-.5)*5;
                    c *= lerp(float3(.45,1.12,1.35),float3(1.52,1.22,.91),smoothstep(.11,.34,value));
                    c *= 1-.49*Band(seam,.045,aa)+.31*Band(seam-.124,.038,aa);
                    c = lerp(c,float3(.023,.226,.255),Band(p.y-.34,.226,aa)*.84);
                    c += float3(.54,.32,.073)*Band(seam+abs(p.y-.34)-.25,.071,aa);
                    return c;
                }
                // Keep low objective inlays, rails and painted signal colors intact.
                float3 source = c;
                float chroma = max(c.r,max(c.g,c.b)) / max(.002,min(c.r,min(c.g,c.b)));
                float rock = smoothstep(-.92,-.72,p.y) * (1-smoothstep(1.7,2.4,chroma));
                // Two tones of slate make the sloping cover legible against pale paving.
                float stratum = p.y+.18*sin(p.x*1.42+p.z*.64)+.041*sin(p.z*3.2);
                float cap = smoothstep(.16,.29,value);
                c *= lerp(float3(.59,1.29,1.49),float3(1.42,.84,.59),cap);
                c += lerp(float3(.006,.039,.045),float3(.105,.058,.018),cap);
                float fleck = Noise(p.xz*float2(.71,1.1));
                c *= 1 + cap*(.13*smoothstep(.57,.61,fleck)-.14*smoothstep(.62,.67,1-fleck));
                c *= .70+.30*smoothstep(-1,-.38,p.y)+.24*Band(stratum-.1,.065,aa);
                return lerp(source,c,rock);
            }

            float3 Highland(float3 c, float3 p, float dist, float aa)
            {
                float value = dot(c,float3(.21,.72,.07));
                float3 paint = max(0,lerp(value.xxx,c,1.42));
                paint *= lerp(float3(.58,1.24,1.48),float3(1.86,1.48,1.05),smoothstep(.07,.31,value));
                if (abs(p.z-_Arcade.x)<1.86 && abs(p.x-_Arcade.w)<_Arcade.z+6 && p.y> -1.05)
                {
                    float x = frac((p.x-_Arcade.w+_Arcade.z)/9+.5)*9-4.5;
                    float2 q = float2(x,p.y-_Arcade.y);
                    float r = length(q);
                    float seam = abs(frac(atan2(max(q.y,0),x)*4.14+.5)-.5)*3.1;
                    float joint = abs(frac((p.y+.52)*.8)-.5);
                    paint = c*float3(1.95,1.53,1.13)+float3(.066,.069,.056);
                    if (q.y > 5.08 || p.y < -.51)
                        paint = c*float3(.24,1.44,1.68);
                    else if (q.y > -.01 && r<4.29)
                        paint *= 1.27-.42*Band(seam,.056,aa)-.25*Band(r-4.19,.06,aa);
                    else if (q.y<-.4)
                        paint *= 1-.33*Band(joint,.028,aa);
                    return paint;
                }
                if (p.y < -.995) return paint * float3(.66,.95,.89);
                // Keep the timber, suspended cargo and sage distinct from distant stone.
                if (dist < 19 && p.y < 8)
                {
                    if (c.r>1.17*c.b && value<.18) return c*float3(2.42,1.20,.85);
                    if (c.g>1.08*c.r) return c*float3(1.18,1.73,1.36);
                    return paint;
                }
                float layer = p.y+.11*p.x+.16*p.z+.84*sin(p.x*.34+p.z*.14);
                paint *= .84+.23*smoothstep(.18,.29,frac(layer*.26));
                float haze = smoothstep(15,77,dist);
                float3 mist = lerp(float3(.35,.68,.71),float3(.37,.52,.86),smoothstep(4,27,p.y));
                return lerp(paint,mist,.055+.64*haze);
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
                if (depth >= .999*_ProjectionParams.z)
                    return half4(lerp(source.rgb,float3(.33,.63,.94),.60*_Gorge.x*_Gorge.y),source.a);
                float3 p = ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
                float aa = clamp(depth/_ScaledScreenParams.y*1.17,.012,.33);
                float along;
                float edge = EdgeDistance(p.xz,along);
                float2 exterior = abs(p.xz-_Basin.xy)-_Basin.zw;
                float3 c = source.rgb;
                if (edge > 0 && abs(p.y+1)<.024)
                    c = Basin(c,p.xz,edge,aa,along);
                else if (edge >= -1.51 && p.y >= -1.03)
                {
                    if (_Stone.w > 0) c = Carving(c,p,edge,aa,along);
                }
                else if (_Gorge.x > 0) c = Highland(c,p,max(exterior.x,exterior.y),aa);
                return half4(lerp(source.rgb,c,_Gorge.y),source.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Spillways"
            ZTest LEqual ZWrite On Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex BankVertex
            #pragma fragment BankFragment
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"
            struct Attributes { float3 position : POSITION; float4 data : TEXCOORD0; half4 color : COLOR; };
            struct Surface
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 data : TEXCOORD1;
                half4 color : COLOR;
            };

            Surface BankVertex(Attributes input)
            {
                Surface output;
                float3 p = input.position;
                float4 m = input.data;
                float t = _Gorge.z;
                if (m.x == 2)
                {
                    p.z += m.z*.084*sin(7*m.y+13*m.z-4*t+m.w);
                    p.x += m.z*.073*sin(11*m.z-2.7*t+m.w);
                }
                if (m.x == 3)
                    p.y += m.y*.17*sin(4*t+m.w*2);
                if (m.x == 4)
                    p.xz += float2(.22,.094)*m.y*sin(t*2.7+.28*p.z+m.w*.34);
                output.world = p;
                output.clipPos = TransformWorldToHClip(p);
                output.color = input.color;
                output.data = m;
                return output;
            }

            half4 BankFragment(Surface input) : SV_Target
            {
                float3 p = input.world;
                float3 n = normalize(cross(ddy(p),ddx(p)));
                if (dot(n,_WorldSpaceCameraPos-p)<0) n = -n;
                ClipCameraSideScenery(p,input.clipPos.xy,1);
                float key = dot(n,float3(-.66,.72,-.21));
                float4 m = input.data;
                half3 paint = input.color.rgb*(.62+.36*smoothstep(-.16,.06,key)+.24*smoothstep(.56,.64,key));
                float t = _Gorge.z;
                if (m.x > .5 && m.x < 1.5)
                {
                    float2 q = p.xz-float2(t*.54,0);
                    float ripple = Noise(q*float2(.37,2.4));
                    float shore = abs(p.z-_Springs.w+.2);
                    float3 dx = abs(p.x-_Springs.xyz);
                    float2 delta = float2(min(dx.x,min(dx.y,dx.z)),p.z-_Springs.w);
                    float r = length(delta*float2(.66,1));
                    float foam = 1-smoothstep(1.34,1.58,r-.57*ripple);
                    float crest = Band(frac(r*.81-t*.4+.14*ripple)-.5,.066,.041)*(1-smoothstep(1.78,3,r));
                    paint = lerp(half3(.016,.31,.40),half3(.049,.55,.55),smoothstep(.42,.55,ripple));
                    paint += .32*smoothstep(2.84,3.22,shore)+.46*smoothstep(.76,.83,ripple);
                    paint = lerp(paint,half3(.89,1.16,1.13),saturate(foam+crest));
                }
                else if (m.x > 1.5 && m.x < 2.5)
                {
                    float fall = m.z-.61*t;
                    float streak = Noise(float2(9*m.y+m.w,fall*4));
                    float shine = smoothstep(.60,.71,streak);
                    float white = smoothstep(.867,.961,abs(m.y)+.07*streak);
                    white += smoothstep(.79,.90,m.z-.13*streak) + .5*(1-smoothstep(0,.23,m.z));
                    paint = lerp(half3(.021,.34,.52),half3(.069,.78,.85),smoothstep(.29,.42,streak));
                    paint += shine*half3(.29,.33,.32);
                    paint = lerp(paint,half3(1,1.39,1.28),saturate(white));
                }
                return half4(paint,_Gorge.y);
            }
            ENDHLSL
        }
    }
}
