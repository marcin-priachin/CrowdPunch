Shader "CrowdPunch/CombatFeedback"
{
    Properties { _Opacity ("Opacity", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ TRAJECTORY_INK
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Opacity;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 edge : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 edge : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.edge = input.edge;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                #if defined(TRAJECTORY_INK)
                    // x runs from the center to the rim. Hollow contact stars also have an inner edge.
                    float t = input.edge.x;
                    float stroke = clamp(fwidth(t), .045, .18);
                    float edge = input.edge.y > .5 ? min(t, 1 - t) : (1 - t) * .5;
                    float ink = 1 - smoothstep(stroke * .5, stroke, edge);
                    color.rgb = lerp(color.rgb, half3(.012, .018, .046), ink);
                    color.a = saturate(color.a * (1 + ink * .85));
                #endif
                return half4(color.rgb, color.a * _Opacity);
            }
            ENDHLSL
        }
    }
}
