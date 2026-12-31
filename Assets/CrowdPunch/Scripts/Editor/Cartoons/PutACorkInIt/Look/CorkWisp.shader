Shader "Hidden/CrowdPunch/Cork wisp"
{
    Properties
    {
        _Drift("Rise", Float) = 0
        _Phase("Curl", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-200" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off ZTest LEqual Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Drift, _Phase;
            CBUFFER_END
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
                float y = i.uv.y;
                float angle = 10.1 * y - _Drift + _Phase;
                float bend = (.075 + .118 * y) * sin(angle) + .022 * sin(angle * 2.0);
                float x = i.uv.x - .5 - smoothstep(0, .34, y) * bend;
                float edge = (.033 + .066 * y) * (1.0 + .22 * cos(angle));
                float a = x / edge;
                float veil = smoothstep(0, .115, y) * (1 - smoothstep(.47, 1, y));
                float body = 1 - smoothstep(.55, 1.15 + .7 * y, abs(a));
                float curl = 1 - smoothstep(.02, .38, abs(a + .58 * cos(angle)));
                return half4(.82, .71, .60, veil * (.36 * body + .16 * curl));
            }
            ENDHLSL
        }
    }
}
