Shader "Hidden/CrowdPunch/Emberworks"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Leave the fighter and enemies to the game's Local Color pass.
            Stencil { Ref 4 ReadMask 4 WriteMask 0 Comp NotEqual Pass Keep }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _Yard;  // sun, plates, stamp, steel
            float4 _Works; // atmosphere, vents, clock, blend
            float4 _Court; // Half extents and edge count from the baked floor.
            float4 _CourtEdges[12];

            // Project onto the nearest wall for the hazard stripe and steel panel seams.
            float OutsideCourt(float2 p, out float along, out float panel)
            {
                float outside = -10000;
                float4 wall = 0;
                for (int i = 0; i < (int)_Court.z; i++)
                {
                    float4 edge = _CourtEdges[i];
                    float d = dot(p,edge.xy)-edge.z;
                    wall = d > outside ? edge : wall;
                    outside = max(outside,d);
                }
                along = dot(p,float2(-wall.y,wall.x));
                panel = along-wall.w;
                return outside;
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

            float Fill(float d, float aa) { return 1-smoothstep(-aa,aa,d); }
            float Line(float d, float width, float aa) { return Fill(abs(d)-width,aa); }

            // Worn brass paint. A toothed die encloses a horned anvil and three flying chips.
            float MakerMark(float2 p, float aa)
            {
                float radius = length(p);
                if (radius > 8.6) return 0;
                float angle = atan2(p.y,p.x+.0001);
                float tooth = abs(frac(angle*(12/6.2831853)+.5)-.5);
                float rim = min(radius-6.55,max(radius-7.45,(tooth-.265+.075*(radius-6.55))*3.6));
                float cog = Fill(max(rim,5.75-radius),aa);
                float rings = Line(radius-8.06,.095,aa) + Line(radius-5.22,.075,aa);
                float2 q = p+float2(.18,.22);
                float face = max(abs(q.y-.77)-.44,max(q.x-3.1,-q.x-3.72));
                float horn = max(abs(q.y-.14)-.47,max(-q.x-2.15-1.42*q.y,q.x-2.04-.73*q.y));
                float waist = max(abs(q.y+1.04)-.85,abs(q.x-.34)-1.12-.63*(q.y+1.1)*(q.y+1.1));
                float foot = max(abs(q.y+2.10)-.35,abs(q.x-.34)-2.10);
                float iron = Fill(min(min(face,horn),min(waist,foot)),aa);
                float2 spark = float2(abs(q.x),q.y-1.55);
                float gleam = min(max(abs(spark.y-1.13)-.84,spark.x-.08-.14*spark.y),
                    max(abs(spark.y-.79)-.59,abs(spark.x-.56-.94*spark.y)-.10-.22*spark.y));
                return saturate(cog+rings+iron+Fill(gleam,aa));
            }

            float3 Plates(float3 c, float2 p, float aa)
            {
                // Register to the staggered 6 x 4 m joints in Painted Foundry.
                float2 cell = p/float2(6,4);
                cell.x += .5 * fmod(abs(floor(cell.y)),2);
                float2 local = (frac(cell)-.5)*float2(6,4);
                float2 d = float2(3,2)-abs(local);
                float joint = min(min(d.x,d.y),.707*(d.x+d.y-.28));
                float lip = d.x < d.y ? step(local.x,0)*.62 : step(0,local.y);
                float fine = 1-smoothstep(.055,.185,aa);
                float variation = Hash(floor(cell));
                c *= lerp(float3(.90,.95,1.04),float3(1.09,1.04,.96),variation);
                c *= 1 + fine*(.26*lip*Line(joint-.115,.055,aa) - .31*Line(joint,.044,aa));
                // A pair of sunk bolts in opposite corners. Drop small hardware at distance.
                if (local.x*local.y < 0 && fine > 0)
                {
                    float2 bolt = d-.36;
                    c *= 1+fine*(.39*Fill(length(bolt+.038)-.108,aa)-.52*Fill(length(bolt)-.12,aa));
                }
                return c;
            }

            float3 FloorColor(float3 c, float2 p, float aa, float edge, float along)
            {
                if (_Yard.x > 0)
                {
                    // Raking light through moving plumes. Broad cool shadow shapes leave
                    // the high-frequency contrast to projectiles and the dotted aim line.
                    float2 drift = (p-float2(.91,.34)*_Works.z)*float2(.053,.081);
                    float plume = Noise(drift)+.17*Noise(drift*2.7);
                    float shade = smoothstep(.57,.74,plume+.08*sin(dot(p,float2(.28,.14))));
                    float outside = 1-smoothstep(1.0,min(18,.68*min(_Court.x,_Court.y)),edge);
                    float cool = max(shade*.79,outside);
                    c *= lerp(float3(1.58,1.32,1.08),float3(.54,.91,1.36),cool);
                    c += float3(.064,.037,.006)*Line(plume-.57,.032,.08)*(1-outside);
                }
                if (_Yard.y > 0) c = Plates(c,p,aa);
                if (_Yard.z > 0)
                {
                    float wear = .48+.52*Noise(p*float2(1.8,3.8));
                    float scale = max(1,21/min(_Court.x,_Court.y));
                    float mark = MakerMark(p*scale,aa*scale);
                    c = lerp(c,c*float3(1.55,1.27,.83)+float3(.075,.035,.01),mark*wear);
                    float stripe = frac((along-edge*1.08)*.44);
                    float paint = Line(edge-1.28,.53,aa)*Line(stripe-.5,.24,aa*.44);
                    paint += Line(edge-2.21,.084,aa);
                    c *= lerp(float3(.46,.60,.76),1,smoothstep(1.86,2.05,edge));
                    c = lerp(c,float3(.91,.46,.085),saturate(paint)*wear*.78);
                }
                return c;
            }

            float3 Steel(float3 c, float3 p, float aa, float outside, float panel)
            {
                float value = dot(c,float3(.21,.72,.07));
                float lit = smoothstep(.06,.32,value);
                c *= lerp(float3(.55,.89,1.58),float3(1.11,1.31,1.43),lit);
                if (outside > -.04)
                {
                    float seam = abs(frac(panel/5.875+.5)-.5)*5.875;
                    float strip = Line(p.y-.52,.075,aa);
                    c *= 1-.46*Line(seam,.046,aa);
                    c *= 1+.34*Line(seam-.10,.036,aa);
                    c = lerp(c,float3(.74,.30,.095),strip*.84);
                    float pair = length(float2(seam-.24,abs(p.y-.02)-.47));
                    c *= 1-.60*Fill(pair-.092,aa);
                }
                else
                {
                    // Carry a warm reflected bevel onto the sloping cover faces.
                    float bevel = smoothstep(.13,.25,value);
                    c = lerp(c,float3(.48,.49,.51) + .18*c,bevel*.54);
                    c += float3(.135,.053,.012)*bevel;
                    c *= lerp(float3(.58,.68,.81),1,smoothstep(-1,-.38,p.y));
                }
                return c;
            }

            float3 Factory(float3 c, float3 p, float outside)
            {
                // Pull copper and brick apart from the blue-green roof and ironwork.
                float gray = dot(c,float3(.21,.72,.07));
                float oxide = smoothstep(.003,.060,c.r-c.b);
                float3 paint = max(0,lerp(gray.xxx,c,1.27));
                paint *= lerp(float3(.80,1.30,1.48),float3(1.72,1.23,.99),oxide);
                float heat = .94+.06*sin(_Works.z*2+floor(p.x*.08)+floor(p.z*.11));
                // Warm the bright, straw-coloured panes, keeping the dark mullions.
                float glass = smoothstep(.125,.22,gray)*(1-smoothstep(.024,.071,abs(c.r-c.g)))
                    *smoothstep(.006,.036,c.g-c.b)*smoothstep(1.7,2.4,p.y);
                paint += float3(1.4,.51,.063)*glass*heat;
                float air = smoothstep(2,63,outside);
                float soot = 1-smoothstep(.3,8,p.y);
                return lerp(paint,lerp(float3(.29,.49,.66),float3(.74,.45,.28),soot),
                    .055+air*.52+soot*.07);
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
                float along, panel;
                float outside = OutsideCourt(p.xz,along,panel);
                float aa = clamp(depth/_ScaledScreenParams.y*1.17,.012,.36);
                float3 c = source.rgb;
                if (outside < 0 && abs(p.y+1)<.024)
                    c = FloorColor(c,p.xz,aa,-outside,along);
                else if (outside <= 1.51 && p.y >= -1.03)
                {
                    if (_Yard.w > 0) c = Steel(c,p,aa,outside,panel);
                }
                else
                {
                    if (_Works.x > 0) c = Factory(c,p,outside);
                }
                return half4(lerp(source.rgb,c,_Works.w),source.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Copper Vents"
            ZTest LEqual ZWrite On Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex SceneryVertex
            #pragma fragment SceneryFragment
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"

            float4 _Works;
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
                output.detail = float2(0,0);
                if (m.w > 0)
                {
                    // Recover the common emitter center before inflating and turning the cloud.
                    float life = frac(_Works.z*(.19 + .055*frac(4*m.w)) + m.w);
                    float radius = (.14+1.57*life)*(1-smoothstep(.72,1,life));
                    float3 q = m.xyz;
                    float angle = 1.5*life + m.w*4;
                    float2 cs = float2(cos(angle),sin(angle));
                    q.xz = float2(dot(q.xz,cs),dot(q.xz,float2(-cs.y,cs.x)));
                    p -= m.xyz;
                    p += float3(life*(.4+3.4*life),life*5.7,life*(.61+.28*sin(9*life+m.w)));
                    p += q*radius;
                    output.color.a = .86*smoothstep(0,.085,life)*(1-smoothstep(.45,1,life));
                    // A continuous light band across the lobes avoids triangle-shaped flicker.
                    output.detail = float2(1, dot(normalize(q),float3(-.42,.88,-.21)) + .08*cos(6*m.x));
                }
                output.world = p;
                output.clipPos = TransformWorldToHClip(p);
                return output;
            }

            half4 SceneryFragment(Surface input) : SV_Target
            {
                // Use faceted metal and a continuous band of light on the steam.
                float3 n = normalize(cross(ddy(input.world),ddx(input.world)));
                float3 view = _WorldSpaceCameraPos-input.world;
                if (dot(n,view)<0) n = -n;
                ClipCameraSideScenery(input.world,input.clipPos.xy,1);
                float key = dot(n,float3(-.69,.706,-.16));
                half3 pigment = input.color.rgb;
                if (input.detail.x > 0)
                {
                    clip(input.color.a-.01);
                    pigment = lerp(half3(.35,.50,.61),half3(1.02,.92,.78),
                        smoothstep(-.20,-.11,input.detail.y));
                }
                else
                {
                    pigment *= .48+.53*smoothstep(-.28,-.11,key)+.48*smoothstep(.51,.61,key);
                    pigment += half3(.28,.14,.054)*smoothstep(.68,.70,key);
                }
                return half4(pigment,_Works.w*input.color.a);
            }
            ENDHLSL
        }
    }
}
