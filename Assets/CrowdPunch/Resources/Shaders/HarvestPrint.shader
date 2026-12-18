Shader "Hidden/CrowdPunch/HarvestPrint"
{
    Properties { [HideInInspector] _CharacterMask("Character stencil", Int) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Stencil { Ref 4 ReadMask [_CharacterMask] WriteMask 0 Comp Equal Pass Keep }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _Layers; // light, outline mode, paving, atmosphere
            float4 _Fair;   // pennants, wind time, overall blend, Punch Pop
            float4 _Drawing; // edge strength, sculpted cel lighting

            float4 _Court; // xz half extents and plane count. Zero planes for characters alone.
            float4 _CourtEdges[12];
            static const float FloorY = -1;

            float OutsideCourt(float2 p)
            {
                float distance = -10000;
                for (int i = 0; i < (int)_Court.z; i++)
                    distance = max(distance, dot(p, _CourtEdges[i].xy) - _CourtEdges[i].z);
                return distance;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = smoothstep(0,1,frac(p));
                return lerp(lerp(Hash(i), Hash(i+float2(1,0)), f.x),
                            lerp(Hash(i+float2(0,1)), Hash(i+1), f.x), f.y);
            }

            float Band(float distance, float width, float aa)
            {
                return 1 - smoothstep(width-aa, width+aa, abs(distance));
            }

            // A worn sun and paired ears of grain, painted into the central stones.
            float Harvest(float2 p, float aa)
            {
                float r = length(p);
                float2 q = float2(abs(p.x),p.y);
                float angle = atan2(q.x, q.y+.0001);
                float rays = smoothstep(.5,.93,cos(angle*16));
                float paint = Band(r-6.1,.12,aa) + Band(r-6.55,.05,aa);
                paint += rays * Band(r-5.25,.48,aa);
                q.x -= 1.4 + q.y*.22;
                paint += Band(q.x,.075,aa)*Band(q.y+.3,2.95,aa);
                q.y -= .35*abs(q.x);
                q.x = abs(q.x)-.48;
                float row = floor(q.y);
                q.y = frac(q.y)-.5-q.x*.42;
                float leaf = length(q*float2(1.9,3.8));
                paint += (1-smoothstep(1-aa*3,1+aa*3,leaf))*step(abs(row),2);
                return saturate(paint);
            }

            float3 Paving(float3 color, float2 p, float aa, float edge)
            {
                // Match the actual stagger and phase of CourtPaving. Chip the corners,
                // pick out the sun-facing lip and lose the fine marks in the distance.
                float2 tile = p / float2(6,4);
                tile.x += .5 * fmod(abs(floor(tile.y)),2);
                float2 id = floor(tile);
                float2 local = (frac(tile)-.5)*float2(6,4);
                float2 d = float2(3,2)-abs(local);
                float chip = .17 + Hash(id)*.22;
                float joint = min(min(d.x,d.y), (d.x+d.y-chip)*.707);
                joint += (Noise(p*2.7)-.5)*.065;
                float lip = local.y > 0 ? 1 : .24;
                float fade = 1-smoothstep(.055,.20,aa);
                float3 slab = color * float3(1.10,.99,1.22);
                slab *= lerp(float3(.91,.94,1.04), float3(1.08,1.04,.94), Hash(id));
                slab *= 1 + fade*(.23*lip*Band(joint-.115,.055,aa) - .23*Band(joint,.037,aa));
                float wear = Noise(p*float2(.7,2.5))*.4+.6;
                float trim = Band(edge-1.6,.15,aa) + Band(edge-2.1,.055,aa);
                slab *= lerp(float3(.60,.72,.92),1,smoothstep(1.4,2,edge));
                float paint = saturate(trim+Harvest(p,aa))*wear;
                return lerp(slab,slab*float3(1.42,1.47,1.54),paint*.75);
            }

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
            }

            // Add a side key to the existing painted material. The depth-normal prepass
            // follows the actual skinned meshes, including deformed crowd equipment.
            static const float3 Sun = float3(-.69,.706,-.16);

            float3 CelLight(float3 color, float2 uv, float3 p, float depth)
            {
                float3 n = SampleSceneNormals(uv);
                if (dot(n,n) < .5) return color;
                float3 view = normalize(_WorldSpaceCameraPos-p);
                float key = dot(n,Sun);
                float edge = 1-saturate(dot(n,view));
                float lit = smoothstep(.13,.21,key);
                float highlight = smoothstep(.75,.82,key);
                float3 violet = float3(.59,.62,.94);
                float3 paint = color * lerp(violet,float3(1.13,1.08,.96),lit);
                paint += sqrt(saturate(color)) * (float3(.055,.058,.11)*(1-lit)
                    + float3(.28,.205,.135)*highlight);
                // Keep the glint directional. A full bright contour flattens the model.
                float glint = smoothstep(.45,.69,edge)*smoothstep(.26,.65,key);
                paint += float3(.63,.43,.20)*glint*sqrt(saturate(color+.025));
                paint += float3(.05,.024,.016)*smoothstep(.3,.72,-n.y);
                return lerp(paint,color,.65*smoothstep(24,56,depth));
            }

            // Short screen-space cast from visible feet, bodies and cover. Avoid
            // sampling outside the image or projecting a distant body across the court.
            float CastShade(float3 p)
            {
                float shade = 0;
                [unroll] for (int i = 1; i <= 14; i++)
                {
                    float3 probe = p + Sun * (.077 * i);
                    float4 clipPos = TransformWorldToHClip(probe);
                    float2 uv = ComputeScreenPos(clipPos).xy / clipPos.w;
                    float gap = clipPos.w - EyeDepth(uv);
                    float weight = smoothstep(.015,.095,gap)*(1-smoothstep(.28,.51,gap));
                    if (all(saturate(uv) == uv)) shade = max(shade,weight*(1-.062*i));
                }
                return shade;
            }

            float3 Outline(float3 color, float2 uv, float depth, bool floorPixel)
            {
                float2 pixel = max(1,_ScaledScreenParams.y/540) / _ScaledScreenParams.xy;
                float4 around = float4(EyeDepth(uv+float2(pixel.x,0)),EyeDepth(uv-float2(pixel.x,0)),
                    EyeDepth(uv+float2(0,pixel.y)),EyeDepth(uv-float2(0,pixel.y)));
                float nearDepth = min(min(around.x,around.y),min(around.z,around.w));
                float strength = (1-smoothstep(29,60,nearDepth))*_Drawing.x;
                if (_Layers.y > 3.5)
                {
                    // Original Harvest Print, for direct comparison.
                    float outline = smoothstep(.028,.075,(depth-nearDepth)/depth);
                    float rim = smoothstep(.046,.13,(max(around.z,around.w)-depth)/depth);
                    if (!floorPixel) color += float3(.24,.15,.075)*rim*strength;
                    return lerp(color,float3(.019,.011,.029),saturate(outline*strength*.92));
                }
                if (floorPixel) return color;
                // Draw on the object side only, using the local costume color. Let
                // the paper show through on edges facing the upper-left light.
                float4 gap = smoothstep(.026,.11,(around-depth)/depth);
                #if UNITY_UV_STARTS_AT_TOP
                    gap.zw = gap.wz;
                #endif
                float shadow = max(gap.x*.8,gap.w);
                float sun = max(gap.y,gap.z);
                float3 tint = color * float3(.24,.19,.38);
                if (_Layers.y < 1.5)
                    return lerp(color,tint,saturate((shadow-.6*sun)*strength*.75));
                if (_Layers.y < 2.5)
                    return lerp(color,tint,saturate(max(sun,shadow)*strength*.81));
                return color + float3(.78,.51,.20) * saturate(sun-shadow*.5) * strength * sqrt(saturate(color+.02));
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
                float outside = OutsideCourt(p.xz);
                float aa = clamp(depth/_ScaledScreenParams.y * 1.45,.012,.45);
                float3 color = source.rgb;
                bool floorPixel = _Court.z > 0 && abs(p.y-FloorY) < .024 && outside < 0;
                float air = smoothstep(1.5,65,outside);
                if (floorPixel && _Layers.z > 0) color = Paving(color,p.xz,aa,-outside);

                if (_Layers.x > 0)
                {
                    float value = dot(color,float3(.213,.715,.072));
                    float lit = smoothstep(.025,.34,value);
                    float3 split = lerp(float3(.74,.87,1.19),float3(1.30,1.26,1.25),lit);
                    color = max(0,lerp(value.xxx,color,1.18))*split + float3(.008,.009,.021);
                    if (floorPixel)
                    {
                        float2 cloud = (p.xz+float2(-.88,-.36)*_Fair.y)*.055;
                        float shade = Noise(cloud)+.18*Noise(cloud*3.1);
                        float patch = smoothstep(.66,.79,shade);
                        float edge = smoothstep(-min(_Court.x,_Court.y)*(19.0/44.0),0,outside);
                        color *= lerp(float3(1.12,1.13,1.18),float3(.55,.74,1.08),max(patch*.72,edge));
                    }
                }

                if (_Fair.w > 0 && outside < 0)
                {
                    if (floorPixel && _Layers.x > 0)
                    {
                        float2 cloud = (p.xz+float2(-.88,-.36)*_Fair.y)*.055;
                        float shade = smoothstep(.60,.66,Noise(cloud)+.18*Noise(cloud*3.1));
                        color *= lerp(float3(1.14,1.06,1.1),float3(.72,.83,1.26),shade);
                        color *= lerp(1,float3(.40,.48,.72),CastShade(p)*.85);
                    }
                    else if (!floorPixel && _Drawing.y > 0 && p.y > FloorY)
                        color = CelLight(color,uv,p,depth);
                }
                if (_Layers.y > 0) color = Outline(color,uv,depth,floorPixel);

                if (_Layers.w > 0 && outside > 0)
                {
                    float3 village = color*float3(.77,.98,1.11);
                    color = lerp(color,lerp(village,float3(.36,.69,.92),.06+.41*air),smoothstep(1.5,6,outside));
                }
                return half4(lerp(source.rgb,color,_Fair.z),source.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Pennants"
            ZTest LEqual ZWrite On Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex SceneryVertex
            #pragma fragment SceneryFragment
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"

            float4 _Fair;
            struct Attributes { float3 position : POSITION; float4 motion : TEXCOORD0; half4 color : COLOR; };
            struct Surface
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 detail : TEXCOORD1;
                half4 color : COLOR;
            };

            Surface SceneryVertex(Attributes input)
            {
                Surface output;
                float3 p = input.position;
                float4 m = input.motion;
                output.color = input.color;
                output.detail = m.xz;
                if (m.z > 0)
                {
                    // The fabric lifts around its stitched top. A slower gust carries the tip.
                    float t = _Fair.y;
                    float wave = sin(t*3.1 + m.z + m.y*2.7 - m.x*3.5);
                    float sway = .31 + .23*sin(t*1.77 + m.z) + .17*wave;
                    float3 wind = abs(m.w) > .5 ? float3(.39,0,.92) : float3(.92,0,.39);
                    p += wind*(sway*m.x);
                    p.y += m.x*(.29*sway*sway + .052*wave);
                }
                output.world = p;
                output.clipPos = TransformWorldToHClip(p);
                return output;
            }

            half4 SceneryFragment(Surface input) : SV_Target
            {
                // Geometric normals follow the deformed triangles and the visible side of the cloth.
                float3 n = normalize(cross(ddy(input.world),ddx(input.world)));
                float3 view = _WorldSpaceCameraPos-input.world;
                if (dot(n,view)<0) n = -n;
                ClipCameraSideScenery(input.world,input.clipPos.xy,1);
                float key = dot(n,float3(-.69,.706,-.16));
                half3 pigment = input.color.rgb;
                if (input.detail.y > 0)
                {
                    float aa = max(.004,fwidth(input.detail.x)*.5);
                    float trim = 1-smoothstep(.043-aa,.043+aa,abs(input.detail.x-.18));
                    pigment = lerp(pigment,half3(1.3,1.07,.62),trim);
                }
                pigment *= .74 + .28*smoothstep(-.21,.12,key) + .21*smoothstep(.58,.68,key);
                pigment = lerp(pigment,half3(.42,.56,.63),.28*smoothstep(35,90,length(view)));
                return half4(pigment,_Fair.z);
            }
            ENDHLSL
        }
    }
}
