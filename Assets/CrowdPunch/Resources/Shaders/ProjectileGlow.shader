Shader "CrowdPunch/VFX/Projectile Glow"
{
    Properties
    {
        [Toggle] _Halo ("Projectile head halo", Float) = 0
        [HideInInspector] _OrbCore ("Orb centre and radius", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/CrowdPunch/Shaders/CombatHighlights.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Halo;
                float4 _OrbCore;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 hue = input.color.rgb;
                half3 light = lerp(hue, half3(1, .97, .9), .68);
                if (_Halo > .5)
                {
                    float radius = length(input.uv * 2 - 1);
                    half falloff = 1 - smoothstep(.23, 1, radius);
                    half inner = 1 - smoothstep(.15, .63, radius);
                    half alpha = falloff * input.color.a;
                    light += hue * (.65h * _CrowdPunchHdrHighlights);
                    return half4(lerp(hue * 1.35, light * 1.55, inner) * alpha, alpha);
                }

                float crossTrail = input.uv.y * 2 - 1;
                half fade = 1 - smoothstep(.41, 1, input.uv.x);
                if (_OrbCore.w > 0)
                {
                    // Measure from the view ray to the sphere. The join follows the visible rim
                    // even when a bounce or a shallow camera angle foreshortens the ribbon.
                    float3 toCore = _OrbCore.xyz - input.positionWS;
                    float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    float radial = length(toCore - view * dot(toCore, view)) / _OrbCore.w;
                    half emerge = smoothstep(.99, 1.57, radial);
                    half highlight = smoothstep(1.27, 2.45, radial);
                    // The boss ribbon keeps a broad painted body and a narrow, offset crest.
                    float featherWidth = clamp(fwidth(crossTrail) * .65, .025, .24);
                    half plume = 1 - smoothstep(.62-featherWidth,.62+featherWidth,abs(crossTrail));
                    half spine = 1 - smoothstep(.15-featherWidth,.15+featherWidth,abs(crossTrail+.09));
                    half alpha = plume * emerge * fade * input.color.a * lerp(.66, .90, highlight);
                    half3 paint = lerp(hue * 1.35, light * 1.48, spine * lerp(.31, .75, highlight));
                    paint += hue * (.6h * spine * highlight * _CrowdPunchHdrHighlights);
                    return half4(paint * alpha, alpha);
                }

                // Across the narrower projectile ribbons, a crisp paint band sits inside a feathered edge.
                float aa = clamp(fwidth(crossTrail) * .65, .015, .22);
                float distance = abs(crossTrail);
                half band = 1 - smoothstep(.53 - aa, .53 + aa, distance);
                half feather = 1 - smoothstep(.35, 1, distance);
                half stripe = 1 - smoothstep(.14 - aa, .23 + aa, abs(crossTrail + .10));
                half opacity = input.color.a * fade;
                half edgeAlpha = feather * .36 * opacity;
                half bandAlpha = band * .94 * opacity;
                half3 paint = lerp(hue * 1.28, light * 1.8, stripe * (.9 - .35 * input.uv.x));
                paint += hue * (.5h * stripe * fade * _CrowdPunchHdrHighlights);
                return half4(paint * bandAlpha + hue * 1.3 * edgeAlpha * (1 - bandAlpha),
                    bandAlpha + edgeAlpha * (1 - bandAlpha));
            }
            ENDHLSL
        }
    }
}
