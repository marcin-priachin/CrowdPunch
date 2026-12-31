Shader "Hidden/CrowdPunch/Cork plate"
{
    Properties { _MainTex ("Ink", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-490" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 Vert(float4 vertex : POSITION) : SV_POSITION
            {
                return float4(vertex.xy * 2, 0, 1);
            }
            half4 Frag(float4 pixel : SV_POSITION) : SV_Target
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, GetNormalizedScreenSpaceUV(pixel));
            }
            ENDHLSL
        }
    }
}
