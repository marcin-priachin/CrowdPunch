Shader "CrowdPunch/WizardZone"
{
    Properties
    {
        _Color ("Fill color and opacity", Color) = (.58,.7,.12,.32)
        _RingColor ("Ring color", Color) = (.58,.7,.12,1)
        _Ring ("Ring opacity", Range(0,1)) = .5525
        [HideInInspector] _Warning ("Warning phase", Float) = 0
        _RingThickness ("Ring thickness (fraction of radius)", Range(0,1)) = .06
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            // Zero source alpha keeps the disc additive. Only the inner keyline darkens the floor.
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color, _RingColor;
            half _Ring, _Warning;
            float _RingThickness;
            CBUFFER_END
            struct Input { float4 vertex: POSITION; float2 uv: TEXCOORD0; };
            struct Output { float4 position: SV_POSITION; float2 uv: TEXCOORD0; };
            Output vert(Input i) { Output o; o.position=TransformObjectToHClip(i.vertex.xyz); o.uv=i.uv; return o; }
            half4 frag(Output i): SV_Target
            {
                float radius=length(i.uv*2-1);
                float inner = 1 - _RingThickness;
                float feather = max(.00001, _RingThickness / 3);
                half ring = _RingThickness > 0 ? smoothstep(inner, inner + feather, radius) : 0;
                float2 p=i.uv*2-1;
                float drifting=sin(p.x*17+_Time.y*.8)*sin(p.y*14-_Time.y*.6);
                // Broad cel bands under the cloud sprites, with the original ownership colors.
                half mottled=.68+.32*smoothstep(.02,.18,drifting);
                half fillOpacity = _Color.a * mottled;
                float band = max(feather, fwidth(radius));
                float keyline = smoothstep(inner - 2 * band, inner - band, radius)
                           * (1 - smoothstep(inner, inner + feather, radius));
                half ink = keyline * saturate(_Ring * 2.2) * step(.00001, _RingThickness);
                // The radius stays fixed. Moving highlights settle into a steady live edge.
                half highlight = 0;
                if (_Warning > .5 && ring > 0)
                    highlight = smoothstep(-.25, .6, sin(atan2(p.y, p.x) * 12 - _Time.y * 13));
                half lip = smoothstep(1 - .5 * _RingThickness, 1 - .5 * _RingThickness + band, radius);
                half ringOpacity = ring * _Ring * (1.18 + .35 * lip + highlight);
                half3 color = _Color.rgb * fillOpacity + _RingColor.rgb * ringOpacity;
                return half4(color * (1 - ink) + half3(.028, .023, .04) * ink, ink);
            }
            ENDHLSL
        }
    }
}
