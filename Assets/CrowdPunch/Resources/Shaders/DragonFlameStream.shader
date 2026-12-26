Shader "CrowdPunch/VFX/Dragon Flame Stream"
{
    Properties
    {
        _NoiseMap("Vefects flow noise", 2D) = "gray" {}
        _SwirlMap("Vefects flame swirls", 2D) = "gray" {}
        _OuterColor("Orange edge", Color) = (1,.16,.015,1)
        _MiddleColor("Yellow flame", Color) = (1,.56,.035,1)
        _CoreColor("Hot cream core", Color) = (1,.91,.43,1)
        [HideInInspector] _PlayerProjectileTint("Player owned projectile tint", Color) = (.7122642,.9956071,1,1)
        _FlowSpeed("Outward flow", Float) = 1.6
        _Brightness("Brightness", Range(0,2)) = 1.15
        [HideInInspector] _CharacterMask("Character stencil bit", Float) = 0
        [HideInInspector] _WriteDepth("Write depth", Float) = 1
        [HideInInspector] _GroundFlame("Ground flame", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+25" }
        Pass
        {
            ZWrite [_WriteDepth]
            ZTest LEqual
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            // A zero read mask accepts every pixel of the regular stream and ground fire.
            // Clear the character bit on a successful blend so overlapping flames tint each pixel once.
            Stencil { Ref 4 ReadMask [_CharacterMask] WriteMask [_CharacterMask] Comp Equal Pass Zero }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/CrowdPunch/Shaders/CombatHighlights.hlsl"
            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            TEXTURE2D(_SwirlMap); SAMPLER(sampler_SwirlMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _OuterColor, _MiddleColor, _CoreColor, _PlayerProjectileTint;
                float _FlowSpeed, _Brightness, _GroundFlame, _CharacterMask;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.world = TransformObjectToWorld(i.positionOS.xyz);
                o.normal = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Only the second draw uses the character bit. LEqual rejects flame behind a body.
                if (_CharacterMask > 0) return half4(.035, .018, .055, .5);
                // Flow changes the painted heat bands on a solid flame skin.
                float time = _Time.y * _FlowSpeed;
                float2 density = lerp(float2(2.4, 1.9), float2(1.4, .84), _GroundFlame);
                float2 flow = i.uv.xy * density - float2(0, time);
                half noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, flow).r;
                half swirl = SAMPLE_TEXTURE2D(_SwirlMap, sampler_SwirlMap,
                    i.uv.xy * density * .74 + float2((noise - .5) * .26, -time * .7)).r;
                float lateral = abs(i.uv.x * 2 - 1);
                float heat = .91 - lateral * .54 - i.uv.y * .30 + i.uv.w * .24
                    + (noise - .5) * .25 + (swirl - .5) * .16;
                // Small upward tongues need broader paint bands to stay readable at arcade distance.
                float plumeCore = (1 - smoothstep(.08, .95, i.uv.y)) * (1 - smoothstep(.13, .86, lateral));
                float plumeHeat = .47 + plumeCore * .39 + i.uv.w * .05 + (noise - .5) * .09 + (swirl - .5) * .04;
                heat = lerp(heat, plumeHeat, _GroundFlame);
                half3 accent = _PlayerProjectileTint.rgb;
                half tint = step(.5, i.uv.z);
                half3 outer = lerp(_OuterColor.rgb, accent * .7, tint * .85);
                half3 middle = lerp(_MiddleColor.rgb, accent, tint * .55);
                half3 color = lerp(outer, middle, smoothstep(.48, .55, heat));
                color = lerp(color, _CoreColor.rgb, smoothstep(.81, .87, heat));
                color *= CombatHighlight(.55h * smoothstep(.81, .94, heat));
                // Shared mesh normals keep the shade bands continuous over the folds and lobes.
                float3 normal = SafeNormalize(i.normal);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float light = dot(normal, float3(-.37, .88, -.29));
                float edgeShade = 1 - smoothstep(.13, .57, abs(dot(normal, view)));
                half3 shade = lerp(half3(.79, .53, .42), half3(1.06, 1, .92), smoothstep(.10, .45, light));
                shade = lerp(shade, half3(.82, .65, .56), edgeShade * .45);
                return half4(color * _Brightness * shade, 1);
            }
            ENDHLSL
        }
    }
}
