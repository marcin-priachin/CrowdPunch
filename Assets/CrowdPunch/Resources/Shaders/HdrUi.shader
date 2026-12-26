Shader "Hidden/CrowdPunch/HDR UI"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _HdrLevels; // UI white, peak and one nit relative to scene white
            float4 _CalibrationStrip;

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 ui = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
                ui.rgb *= _HdrLevels.x;
                if (_CalibrationStrip.z <= 0) return ui;
                // Blit's UV already follows the offscreen canvas, including on Direct3D.
                float2 p = (input.texcoord - _CalibrationStrip.xy) / _CalibrationStrip.zw;
                if (any(p < 0) || any(p >= 1)) return ui;

                // Three whites, then a short near-black staircase at the bottom of each.
                float column = floor(p.x * 3);
                p.x = frac(p.x * 3);
                float level = column == 0 ? 1 : column == 1 ? _HdrLevels.x : _HdrLevels.y;
                if (p.y < .18)
                    level = (p.x < .25 ? 0.0 : p.x < .5 ? .05 : p.x < .75 ? .25 : 1.0) * _HdrLevels.z;
                else if (column == 2)
                {
                    float2 d = abs(p - float2(.5, .59));
                    if ((d.x < .1 && d.y < .045) || (d.x < .017 && d.y < .26)) level *= .9;
                }
                if (p.x < .015 || p.x > .985 || abs(p.y - .18) < .02) level = 0;
                return float4(level.xxx, 1);
            }
            ENDHLSL
        }
    }
}
