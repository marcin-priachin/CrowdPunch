Shader "CrowdPunch/VFX/Projectile Glow"
{
    Properties
    {
        [Toggle] _Halo ("Projectile head halo", Float) = 0
        [HideInInspector] _OrbBlendLength ("Orb attachment blend", Float) = 0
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

            CBUFFER_START(UnityPerMaterial)
                float _Halo;
                float _OrbBlendLength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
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
                    return half4(lerp(hue * 1.35, light * 1.55, inner) * alpha, alpha);
                }

                // Across the ribbon, a crisp paint band sits inside a feathered edge.
                float crossTrail = input.uv.y * 2 - 1;
                float aa = clamp(fwidth(crossTrail) * .65, .015, .22);
                float distance = abs(crossTrail);
                half band = 1 - smoothstep(.53 - aa, .53 + aa, distance);
                half feather = 1 - smoothstep(.35, 1, distance);
                half stripe = 1 - smoothstep(.14 - aa, .23 + aa, abs(crossTrail + .10));
                // The head is at U=0, inside the sphere. Orb opacity rises through the join.
                half emerge = _OrbBlendLength > 0 ? smoothstep(0, _OrbBlendLength, input.uv.x) : 1;
                half fade = 1 - smoothstep(.41, 1, input.uv.x);
                half opacity = input.color.a * fade * emerge;
                half edgeAlpha = feather * .36 * opacity;
                half bandAlpha = band * .94 * opacity;
                half3 paint = lerp(hue * 1.28, light * 1.8, stripe * (.9 - .35 * input.uv.x));
                paint = lerp(hue * 1.7, paint, emerge);
                return half4(paint * bandAlpha + hue * 1.3 * edgeAlpha * (1 - bandAlpha),
                    bandAlpha + edgeAlpha * (1 - bandAlpha));
            }
            ENDHLSL
        }
    }
}
