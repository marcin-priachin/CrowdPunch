Shader "Hidden/CrowdPunch/Safest Place/Comet"
{
    SubShader
    {
        Tags { "Queue"="Transparent+50" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4x4 _ExportVP;
            float _Export;
            struct Varyings { float4 position : SV_POSITION; float4 color : COLOR0; };
            Varyings vert(float4 vertex : POSITION, float4 tint : COLOR)
            {
                Varyings o;
                o.position = _Export > .5 ? mul(_ExportVP, vertex) : UnityObjectToClipPos(vertex);
                o.color = tint;
                return o;
            }
            float4 frag(Varyings i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
