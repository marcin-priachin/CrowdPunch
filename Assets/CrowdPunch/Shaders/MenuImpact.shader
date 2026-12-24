Shader "CrowdPunch/Menu Impact"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+100" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 offset : TEXCOORD0;
            };

            // Project the contact point into the illustrated background as the view turns.
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                float4 center = TransformObjectToHClip(0);
                o.position = float4(position.xy * 2, lerp(UNITY_RAW_FAR_CLIP_VALUE, UNITY_NEAR_CLIP_VALUE, .0001), 1);
                o.offset = (o.position.xy - center.xy / center.w) * float2(1, _ProjectionParams.x)
                    * center.w / float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.offset;
                float radius = length(p);
                float angle = atan2(p.y, p.x + 1e-6);
                float ray = sin(23 * angle + sin(9 * angle) * 1.4);
                float band = smoothstep(.5, .55, ray) * smoothstep(.65, 3, radius);
                half3 ink = lerp(half3(.09,.42,.80), half3(.012,.036,.20),
                    smoothstep(.5, 6, radius + p.y * .28));
                ink *= 1 + .30 * band;
                float2 cell = frac(float2(p.x+p.y,p.x-p.y) * 14) - .5;
                float dots = length(cell) - .31 * smoothstep(1.7, 4.8, radius);
                ink *= .74 + .26 * smoothstep(-.05, .05, dots);
                // Long, uneven spikes and detached flecks make the launch read in silhouette.
                float tooth = abs(frac(angle * (13 / TWO_PI) + .11 * sin(5 * angle)) - .5) * 2;
                float spike = pow(1 - tooth, 2.4);
                float burst = .61 + spike * (1.16 + .49 * sin(7 * angle));
                float edge = radius - burst;
                float aa = max(.01, fwidth(edge));
                ink = lerp(ink, half3(1,.30,.015), 1 - smoothstep(.04, .04 + aa, edge));
                ink = lerp(ink, half3(1,.78,.08), 1 - smoothstep(-.05, -.05 + aa, edge));
                ink = lerp(ink, half3(1,.99,.81), 1 - smoothstep(-aa, aa, radius - .74 * burst));
                float fleck = abs(radius - (1.7 + .48 * sin(4 * angle))) + 1.8 * tooth;
                ink = lerp(ink, half3(1,.87,.19), 1 - smoothstep(.16, .16 + fwidth(fleck), fleck));
                return half4(ink, 1);
            }
            ENDHLSL
        }
    }
}
