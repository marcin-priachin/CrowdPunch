Shader "Hidden/CrowdPunch/Cork shadow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-200" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend DstColor OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output Vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Output o;
                o.position = TransformObjectToHClip(vertex.xyz);
                o.uv = uv;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float radius = length((i.uv - .5) * 2);
                half cover = 1 - smoothstep(.963, .998, radius);
                return half4(.073, .045, .268, .55) * cover;
            }
            ENDHLSL
        }
    }
}
