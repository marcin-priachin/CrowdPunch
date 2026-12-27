Shader "CrowdPunch/VFX/Mushroom Beam Glow"
{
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

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float across : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.across = input.uv.x;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (input.across < 0)
                    return half4(input.color.rgb * input.color.a, input.color.a);

                // Both edges of the glow reach zero opacity inside the swept beam radius.
                float distance = abs(input.across * 2 - 1);
                float aa = clamp(fwidth(distance) * .65, .015, .24);
                half core = 1 - smoothstep(.20 - aa, .24 + aa, distance);
                half body = 1 - smoothstep(.46 - aa, .52 + aa, distance);
                half halo = (1 - smoothstep(.24, 1, distance)) * .65 * input.color.a;
                half bodyAlpha = body * .96;
                half3 hue = input.color.rgb;
                half3 highlight = lerp(hue, half3(1, .97, .91), .82);
                half3 paint = lerp(hue * 1.55, highlight * lerp(1.55, 2.35, input.color.a), core);
                paint += hue * (.55h * core * _CrowdPunchHdrHighlights);
                return half4(paint * bodyAlpha + hue * 1.38 * halo * (1 - bodyAlpha),
                    bodyAlpha + halo * (1 - bodyAlpha));
            }
            ENDHLSL
        }
    }
}
