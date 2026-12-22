Shader "Hidden/CrowdPunch/MarketingStudio"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        float4 _Top, _Bottom, _Ink, _Focus, _Style, _TexTransform;
        float4 _Key, _Fill, _Rim, _Direction, _Wash;
        float4 _FillDir, _RimDir, _Eyes;
        float _Portrait, _Fighter, _Softness, _Highlights, _Matte;
        float4x4 _Clip, _Normal, _LightView, _Model;
        float _Glyph, _Crisp, _Detail, _ShadowStrength, _Defocus, _RedAsAlpha;
        sampler2D _BumpMap, _ShadowMap;
        float4 _ShadowMap_TexelSize;

        struct Varyings
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 normal : TEXCOORD1;
            float gradient : TEXCOORD2;
            float3 shadow : TEXCOORD3;
            float4 tangent : TEXCOORD4;
        };

        Varyings Project(appdata_full v)
        {
            Varyings o;
            o.position = mul(_Clip, v.vertex);
            o.uv = v.texcoord.xy;
            o.normal = mul((float3x3)_Normal, v.normal);
            o.gradient = v.texcoord1.x;
            o.shadow = mul(_LightView, mul(_Model, v.vertex)).xyz * .5 + .5;
            o.tangent = float4(mul((float3x3)_Normal, v.tangent.xyz), v.tangent.w);
            return o;
        }

        // Compose in display space, storing premultiplied coverage until the final pass.
        float4 Source(float2 uv, float bias)
        {
            float4 pixel = tex2Dbias(_MainTex, float4(uv, 0, bias));
            #ifndef UNITY_COLORSPACE_GAMMA
                pixel.rgb = LinearToGammaSpace(pixel.rgb);
            #endif
            return pixel;
        }
        ENDCG

        Pass // 0  Backdrop
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Backdrop
            float4 Backdrop(v2f_img i) : SV_Target
            {
                float2 d = (i.uv - _Focus.xy) * float2(_Focus.z, 1);
                float r = length(d);
                float angle = atan2(d.y, d.x + 0.00001);
                float rays = sin(27 * angle + 1.8 * sin(11 * angle));
                float glow = smoothstep(0, .94, r / max(1, _Focus.z * .75));
                float3 color = lerp(_Top.rgb, _Bottom.rgb, glow);
                color += _Style.x * smoothstep(.06, .48, r) * smoothstep(.52, .56, rays) * (1 - color);
                float2 grid = frac(mul(float2x2(.866, -.5, .5, .866), d * _Focus.w)) - .5;
                float dotMask = 1 - smoothstep(.21, .32, length(grid));
                return float4(color * (1 - dotMask * glow * _Style.y), 1);
            }
            ENDCG
        }

        Pass // 1  Posed geometry, self-occlusion within a layer
        {
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma vertex Project
            #pragma fragment Surface
            #pragma target 3.0
            #include "StudioPortrait.cginc"
            float Occlusion(float3 shadow, float cosine)
            {
                if (_ShadowStrength <= 0) return 0;
                // Skinning can leave the shading normal facing the light while the
                // actual triangle is nearly edge-on. Bias from the receiver plane.
                float3 plane = cross(ddx(shadow), ddy(shadow));
                float2 texel = _ShadowMap_TexelSize.xy;
                float slope = min(8, length(plane.xy) / max(abs(plane.z), 1e-12));
                float bias = texel.x * (.85 + 1.65 * slope);
                if (_Portrait > 0) bias = max(bias * 1.6, .0011);
                float2 grid = shadow.xy / texel - .5;
                float2 centre = (floor(grid) + .5) * texel;
                float blocked = 0;
                [unroll] for (int x = -1; x <= 2; x++)
                [unroll] for (int y = -1; y <= 2; y++)
                {
                    float2 uv = centre + float2(x, y) * texel;
                    float2 weight = saturate(2 - abs(float2(x, y) - frac(grid)));
                    float gap = shadow.z - tex2Dlod(_ShadowMap, float4(uv, 0, 0)).r;
                    blocked += weight.x * weight.y * smoothstep(bias, bias + lerp(.0018, .009, _Portrait), gap);
                }
                return _ShadowStrength * smoothstep(.02, lerp(.26, .46, _Portrait), cosine) * blocked / 9;
            }
            float4 Surface(Varyings i) : SV_Target
            {
                float2 uv = i.uv * _TexTransform.xy + _TexTransform.zw;
                float4 base = Source(uv, -_Crisp * _Detail);
                clip(base.a - .25);
                float3 n = normalize(i.normal);
                float light = dot(n, _Direction.xyz);
                float ramp = .12 + .3 * saturate(light + .4) + .36 * smoothstep(-.05, .02, light)
                             + .22 * smoothstep(.68, .75, light);
                float3 albedo = base.rgb * _Top.rgb;
                if (_Crisp > 0)
                {
                    float shadow = Occlusion(i.shadow, light);
                    if (_Portrait > 0) return float4(Portrait(i, n, base.rgb, shadow), 1);
                    if (dot(i.tangent.xyz, i.tangent.xyz) > .00001)
                    {
                        float3 t = normalize(i.tangent.xyz);
                        float3 b = cross(n, t) * i.tangent.w;
                        float3 bump = UnpackNormal(tex2D(_BumpMap, uv));
                        n = normalize(n + (t * bump.x + b * bump.y) * _Detail * .36);
                    }
                    light = dot(n, _Direction.xyz);
                    float aa = max(.038, fwidth(light) * .85);
                    ramp = .06 + .24 * saturate(light + .22)
                         + .48 * smoothstep(.08 - aa, .08 + aa, light)
                         + .22 * smoothstep(.67 - aa, .67 + aa, light);
                    ramp *= 1 - shadow;
                    albedo = saturate((albedo - .5) * (1 + .11 * _Detail) + .5);
                }
                float edge = pow(saturate(1 - abs(n.z)), 3) * saturate(.4 - n.x);
                return float4(albedo * (_Fill.rgb + _Key.rgb * ramp) + _Rim.rgb * edge, 1);
            }
            ENDCG
        }

        Pass // 2  Glyphs and image layers
        {
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex Project
            #pragma fragment Graphic
            #pragma target 3.0
            float4 Graphic(Varyings i) : SV_Target
            {
                float4 pixel = Source(i.uv, _Defocus);
                if (_RedAsAlpha > 0)
                    pixel = float4(1, 1, 1, tex2Dbias(_MainTex, float4(i.uv, 0, _Defocus)).r);
                float3 color = lerp(pixel.rgb * _Top.rgb, lerp(_Bottom.rgb, _Top.rgb, i.gradient), _Glyph);
                return float4(color * pixel.a, pixel.a);
            }
            ENDCG
        }

        Pass // 3  Ink, drop shadow and opacity
        {
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Composite
            float Coverage(float2 uv)
            {
                return all(uv >= 0) && all(uv <= 1) ? tex2Dlod(_MainTex, float4(uv, 0, 0)).a : 0;
            }
            float4 Composite(v2f_img i) : SV_Target
            {
                float4 pixel = tex2D(_MainTex, i.uv);
                float2 stepUV = abs(_MainTex_TexelSize.xy);
                float2 shadow = i.uv + float2(-.35, 1) * _Style.y * stepUV;
                float a = Coverage(shadow);
                if (_Style.x > 0 && pixel.a < 1)
                {
                    int steps = clamp((int)ceil(_Style.x * 4), 16, 96);
                    [loop] for (int j = 0; j < steps; j++)
                    {
                        float angle = 6.2831853 * j / steps;
                        float2 offset = float2(cos(angle), sin(angle)) * stepUV * _Style.x;
                        a = max(a, max(Coverage(i.uv + offset), Coverage(shadow + offset)));
                    }
                }
                return (pixel + float4(_Ink.rgb, 1) * a * _Ink.a * (1 - pixel.a)) * _Top.a;
            }
            ENDCG
        }

        Pass // 4  Straight alpha for PNG and the Unity preview
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Resolve
            float4 Resolve(v2f_img i) : SV_Target
            {
                float4 pixel = tex2D(_MainTex, i.uv);
                return float4(lerp(pixel.rgb / max(pixel.a, .00001), _Wash.rgb, _Wash.a), pixel.a);
            }
            ENDCG
        }

        Pass // 5  Nearest surface in normalized light space
        {
            Blend One One
            BlendOp Min
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex LightProject
            #pragma fragment LightDepth
            Varyings LightProject(appdata_full v)
            {
                Varyings o = Project(v);
                o.position = float4(o.shadow.xy * 2 - 1, .5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.position.y *= -1;
                #endif
                return o;
            }
            float4 LightDepth(Varyings i) : SV_Target
            {
                clip(tex2D(_MainTex, i.uv * _TexTransform.xy + _TexTransform.zw).a - .25);
                return i.shadow.zzzz;
            }
            ENDCG
        }

        Pass // 6  Average four subpixel samples, including coverage
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Accumulate
            float4 Accumulate(v2f_img i) : SV_Target
            {
                return tex2D(_MainTex, i.uv) * .25;
            }
            ENDCG
        }
    }
}
