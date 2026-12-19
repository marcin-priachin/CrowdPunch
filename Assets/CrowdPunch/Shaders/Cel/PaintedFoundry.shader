Shader "CrowdPunch/Cel/Painted Foundry"
{
    Properties
    {
        [MainColor] _BaseColor("Surface tint", Color) = (.6,.6,.6,1)
        [MainTexture] _BaseMap("Surface texture", 2D) = "white" {}
        _DirtMap("Path texture", 2D) = "white" {}
        _TextureScale("Repeats per metre", Float) = .2
        _TextureStrength("Painted detail", Range(0,1)) = .6
        [ToggleUI] _AtlasColor("Preserve imported UV colour", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        _Meadow("Blend meadow and paths", Float) = 0
        _Bounds("Arena centre XZ / half size XZ", Vector) = (0,0,20,20)
        [HideInInspector] _CourtPaintBounds("Playable floor centre XZ / half size XZ", Vector) = (0,0,0,0)
        _PathColor("Path tint", Color) = (.56,.43,.25,1)
        _Variation("Large colour variation", Range(0,.5)) = .12
        _PlasterGrain("Plaster wash", Range(0,.2)) = 0
        _ShadowColor("Painted shadow pigment", Color) = (.43,.48,.65,1)
        _LightColor("Painted light pigment", Color) = (1,.92,.79,1)
        _WashColor("Undertone wash", Color) = (.6,.4,.3,1)
        _WashStrength("Pigment wash strength", Range(0,1)) = .18
        _GrainStrength("Dry brush grain", Range(0,.3)) = .07
        _SeamStrength("Drawn roof seams", Range(0,1)) = 0
        _Window("Painted glazing", Float) = 0
        _Contrast("Lighting contrast", Range(0,1)) = .8
        [ToggleUI] _ContinuousPaint("Continuous spatial pigment", Float) = 0
        _StrataStrength("Quarry layer variation", Range(0,.3)) = 0
        _MineralStrength("Fine mineral variation", Range(0,.2)) = 0
        _MarbleStrength("Painted marble veins", Range(0,1)) = 0
        _MarbleScale("Marble detail per metre", Float) = .42
        _MarbleVeinColor("Marble vein pigment", Color) = (.45,.53,.62,1)
        _MarbleSlabStrength("Marble paving joints", Range(0,1)) = 0
        _MarbleSlabSize("Marble slab metres", Float) = 6
        [ToggleUI] _CameraCutaway("Camera-side decoration cutaway", Float) = 0
        [HideInInspector] _ArenaDepthRole("Arena depth role", Float) = 0
        [Enum(None,0,Scenery,1,ExteriorGround,2,SilhouetteScenery,3)] _SceneryHaze("Arena exterior haze", Float) = 0
        [ToggleUI] _ObjectSpacePaint("Paint follows moving parts", Float) = 0
        [ToggleUI] _UseEntityColor("Animated entity tint", Float) = 0
        [ToggleUI] _MultiplyEntityColor("Multiply authored pigment by entity tint", Float) = 0
        [ToggleUI] _ReceiveShadows("Receive cast shadows", Float) = 1
        [HideInInspector] _BakedShadowMask("Baked receiver visibility",2D)="white" {}
        [HideInInspector] _BakedShadowST("Baked receiver UV transform",Vector)=(1,1,0,0)
        [HideInInspector] _UseBakedShadowMask("Explicit baked receiver",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "UniversalMaterialType"="Lit" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _PathColor;
            half4 _ShadowColor, _LightColor, _WashColor;
            float _WashStrength, _GrainStrength, _SeamStrength, _Window, _Contrast;
            float4 _BakedShadowST;
            float4 _Bounds;
            float4 _CourtPaintBounds;
            float _TextureScale, _TextureStrength, _Meadow, _Variation, _ReceiveShadows, _PlasterGrain;
            float _UseBakedShadowMask;
            float _CameraCutaway;
            float _ArenaDepthRole;
            float _SceneryHaze;
            float _ObjectSpacePaint;
            float _UseEntityColor, _MultiplyEntityColor;
            float _AtlasColor, _Cull;
            float _ContinuousPaint, _StrataStrength, _MineralStrength;
            float _MarbleStrength, _MarbleScale, _MarbleSlabStrength, _MarbleSlabSize;
            half4 _MarbleVeinColor;
            float4 _BaseMap_ST;
        CBUFFER_END
        #ifdef UNITY_DOTS_INSTANCING_ENABLED
            UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                UNITY_DOTS_INSTANCED_PROP(float4, _BaseColor)
                UNITY_DOTS_INSTANCED_PROP(float, _ArenaDepthRole)
            UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)
        #endif
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DirtMap); SAMPLER(sampler_DirtMap);
        TEXTURE2D(_BakedShadowMask); SAMPLER(sampler_BakedShadowMask);
        float _CrowdPunchBakedShadowsOnly;
        float _CrowdPunchDisableCameraSceneryTint;
        #include "SceneryCutaway.hlsl"
        #include "ObjectivePaint.hlsl"
        #include "ArenaSceneryHaze.hlsl"
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float2 lightmapUV : TEXCOORD1;
            float4 villageWind : TEXCOORD7;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half fog : TEXCOORD2;
            float2 lightmapUV : TEXCOORD3;
            float2 receiverUV : TEXCOORD4;
            float2 uv : TEXCOORD5;
            float3 paintPosition : TEXCOORD6;
            half3 paintNormal : TEXCOORD7;
            nointerpolation half depthRole : TEXCOORD8;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        void ApplyVillageWind(float4 data, inout float3 positionWS, inout float3 normalWS)
        {
            // The village meshes carry their weights or axle offsets in UV8 so static
            // batching can transform their vertices without losing the authored motion.
            if (data.w == 67)
            {
                float phase = dot(positionWS.xz, float2(.082, .057));
                float sway = sin(_Time.y * .83 - phase) * .72 + sin(_Time.y * 1.31 + phase * .61) * .28;
                float crosswind = sin(_Time.y * .68 - phase * .84 + 1.4) * .42;
                positionWS.xz += data.x * (sway * float2(.86, .51) + crosswind * float2(-.51, .86));
            }
            else if (data.w == 68)
            {
                // 5.5 degrees per second, with a gentle variation in speed.
                float s, c;
                sincos(_Time.y * .096 + sin(_Time.y * .19) * .06, s, c);
                float2x2 rotation = float2x2(c, -s, s, c);
                positionWS.xy += mul(rotation, data.xy) - data.xy;
                normalWS.xy = mul(rotation, normalWS.xy);
            }
        }
        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            ApplyVillageWind(input.villageWind, positionWS, normalWS);
            output.positionCS = TransformWorldToHClip(positionWS);
            output.positionWS = positionWS;
            output.normalWS = normalWS;
            output.uv=input.uv;
            output.paintPosition=input.positionOS.xyz*3;
            output.paintNormal=input.normalOS;
            output.lightmapUV=input.lightmapUV*unity_LightmapST.xy+unity_LightmapST.zw;
            output.receiverUV=input.lightmapUV*_BakedShadowST.xy+_BakedShadowST.zw;
            output.fog = ComputeFogFactor(output.positionCS.z);
            output.depthRole = _CameraCutaway * 2;
            #ifdef UNITY_DOTS_INSTANCING_ENABLED
                output.depthRole = max(output.depthRole, UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float, _ArenaDepthRole));
            #endif
            return output;
        }
        float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
        half3 CourtPaving(float2 positionXZ)
        {
            float2 relative = abs(positionXZ - _CourtPaintBounds.xy) / max(_CourtPaintBounds.zw, .01);
            half perimeter = smoothstep(.52, .94, max(relative.x, relative.y));
            float2 slab = positionXZ / float2(6, 4);
            // Take derivatives before staggering rows to keep the mortar stable at row boundaries.
            float2 aa = max(fwidth(slab), .002);
            slab.x += .5 * fmod(abs(floor(slab.y)), 2);
            float2 edge = abs(frac(slab) - .5);
            float2 seam = smoothstep(float2(.485, .482) - aa, .499 + aa, edge);
            half pigment = (.95 + .08 * Hash(floor(slab))) * (1 - .10 * max(seam.x, seam.y));
            return lerp(half3(1.12,1.05,.94), half3(.77,.85,.97), perimeter) * pigment;
        }
        float Noise(float2 p)
        {
            float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
            return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
        }
        float SpatialHash(float3 p)
        {
            p=frac(p*.1031); p+=dot(p,p.yzx+33.33);
            return frac((p.x+p.y)*p.z);
        }
        float SpatialNoise(float3 p)
        {
            float3 i=floor(p),f=frac(p); f=f*f*(3-2*f);
            float lower=lerp(lerp(SpatialHash(i),SpatialHash(i+float3(1,0,0)),f.x),
                lerp(SpatialHash(i+float3(0,1,0)),SpatialHash(i+float3(1,1,0)),f.x),f.y);
            float upper=lerp(lerp(SpatialHash(i+float3(0,0,1)),SpatialHash(i+float3(1,0,1)),f.x),
                lerp(SpatialHash(i+float3(0,1,1)),SpatialHash(i+1),f.x),f.y);
            return lerp(lower,upper,f.z);
        }
        half Detail(half3 sampleColor)
        {
            // Use the painted value structure while keeping a coherent chapter palette.
            return lerp(1, clamp(.62+dot(sampleColor,half3(.2126,.7152,.0722))*1.4,.65,1.25), _TextureStrength);
        }
        #include "PaintedMarble.hlsl"
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ClipCameraSideScenery(input.positionWS,input.positionCS.xy,_CameraCutaway);
                half4 baseColor=_BaseColor;
                #ifdef UNITY_DOTS_INSTANCING_ENABLED
                    {
                    half4 entityColor=UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4,_BaseColor);
                    // Multiplicative phase tint is opt-in; existing skins retain replacement semantics.
                    baseColor=lerp(baseColor,lerp(entityColor,baseColor*entityColor,_MultiplyEntityColor),_UseEntityColor);
                    }
                #endif
                half3 n=normalize(input.normalWS);
                float3 p=input.positionWS;
                float3 painted=lerp(p,input.paintPosition,_ObjectSpacePaint);
                half3 paintedNormal=normalize(lerp(n,input.paintNormal,_ObjectSpacePaint));
                half3 weights=pow(abs(paintedNormal),4); weights/=max(dot(weights,half3(1,1,1)),.001);
                // World projection also works on imported atlas models and UV-less ECS floors.
                half3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,painted.zy*_TextureScale).rgb*weights.x
                    + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,painted.xz*_TextureScale).rgb*weights.y
                    + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,painted.xy*_TextureScale).rgb*weights.z;
                // Stable world projection: pigment does not swim with the orbit camera.
                float2 paintUV=painted.zy*weights.x+painted.xz*weights.y+painted.xy*weights.z;
                half macro=Noise(paintUV*.27);
                half brush=Noise(paintUV*float2(.65,2.8)+macro*1.4);
                if(_ContinuousPaint>.5)
                {
                    // Sample space, not a normal-weighted mixture of coordinates. A face
                    // normal can change the cel band without tearing the pigment field.
                    macro=SpatialNoise(painted*.45);
                    brush=SpatialNoise(painted*float3(.85,1.1,.85)+macro*.3);
                }
                half3 albedo=lerp(baseColor.rgb,_WashColor.rgb,saturate(macro*.8+brush*.4)*_WashStrength);
                albedo*=Detail(tex)*(1+(brush-.5)*_Variation*2);
                // Imported village trim/flower atlases keep their authored colour and UVs.
                if(_AtlasColor>.5)
                    albedo*=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv*_BaseMap_ST.xy+_BaseMap_ST.zw).rgb;
                // Fade subpixel pigment to prevent shimmer at the far skyline.
                half grainFade=1-saturate(max(length(ddx(paintUV)),length(ddy(paintUV)))*12);
                half grain=Noise(paintUV*19);
                if(_ContinuousPaint>.5)
                {
                    grainFade=1-saturate(max(length(ddx(painted)),length(ddy(painted)))*12);
                    grain=SpatialNoise(painted*19);
                    if(_StrataStrength>.001)
                    {
                        float warp=SpatialNoise(painted*.14);
                        float layers=SpatialNoise(float3(painted.x*.12,painted.y*1.45+warp*.15,painted.z*.12));
                        albedo*=1+(layers-.5)*_StrataStrength;
                    }
                    if(_MineralStrength>.001)
                    {
                        float mineral=SpatialNoise(painted*2.8);
                        float mineralFade=1-saturate(max(length(ddx(painted)),length(ddy(painted)))*2.8);
                        albedo*=1+(mineral-.5)*_MineralStrength*mineralFade;
                    }
                }
                albedo*=1+(grain-.5)*_GrainStrength*grainFade;
                if(_MarbleStrength>.001)
                    albedo=ApplyPaintedMarble(albedo,painted);
                if(_SeamStrength>.001)
                {
                    float axis=abs(n.x)>abs(n.z)?p.z:p.x;
                    float seamUV=axis*.72+(Noise(paintUV*.7)-.5)*.035;
                    float d=abs(frac(seamUV)-.5);
                    float aa=max(fwidth(seamUV),.002);
                    half seam=1-smoothstep(.014,.014+aa,d);
                    albedo=lerp(albedo,albedo*_ShadowColor.rgb,seam*_SeamStrength);
                }
                if(_Window>.5)
                {
                    float2 uv=input.uv;
                    float edge=min(min(uv.x,1-uv.x),min(uv.y,1-uv.y));
                    float inset=smoothstep(.045,.06,edge+(Noise(uv*9)-.5)*.012);
                    half3 glass=lerp(baseColor.rgb,_WashColor.rgb,smoothstep(.15,.85,uv.y));
                    albedo=lerp(_ShadowColor.rgb*.35,glass,inset);
                    // A single painted reflection, with no view-dependent specular.
                    albedo+=pow(saturate(1-abs(uv.x*.7+uv.y-.85)*13),2)*.035*inset;
                }
                if(_Meadow>.5)
                {
                    float2 q=abs(p.xz-_Bounds.xy);
                    // Keep the same lattice value on both sides of each world-space path cell.
                    float edgeNoise=(SpatialNoise(float3(p.xz*.35,0))-.5)*1.6
                        +(SpatialNoise(float3(p.xz*1.2,0))-.5)*.45;
                    float side=abs(q.x-(_Bounds.z+5));
                    float north=q.x;
                    float sideMask=(1-smoothstep(2,3.2,side+edgeNoise))*(1-smoothstep(_Bounds.w+10,_Bounds.w+18,q.y));
                    float northMask=(1-smoothstep(2.8,4,north+edgeNoise))*(1-smoothstep(_Bounds.w+31,_Bounds.w+40,q.y));
                    float outside=smoothstep(-.5,1,max(q.x-_Bounds.z,q.y-_Bounds.w));
                    half path=max(sideMask,northMask)*outside;
                    half dirt=Detail(SAMPLE_TEXTURE2D(_DirtMap,sampler_DirtMap,p.xz*.22).rgb);
                    albedo=lerp(albedo,_PathColor.rgb*dirt,path);
                }
                float4 shadowCoord=TransformWorldToShadowCoord(p);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    shadowCoord=ComputeScreenPos(TransformWorldToHClip(p));
                #endif
                half4 shadowMask=SAMPLE_SHADOWMASK(input.lightmapUV);
                if(_UseBakedShadowMask>.5)
                    shadowMask=SAMPLE_TEXTURE2D(_BakedShadowMask,sampler_BakedShadowMask,input.receiverUV);
                Light sun=GetMainLight(shadowCoord,p,shadowMask);
                if(_CrowdPunchBakedShadowsOnly>.5)
                    sun.shadowAttenuation=step(.5,BakedShadow(shadowMask,_MainLightOcclusionProbes,half4(1,0,0,0)));
                half ndl=saturate(dot(n,sun.direction));
                half feather=max(fwidth(ndl)*1.5,.018);
                half band=.20+.42*smoothstep(.23-feather,.23+feather,ndl)+.38*smoothstep(.68-feather,.68+feather,ndl);
                half visibility=lerp(1,sun.shadowAttenuation,_ReceiveShadows);
                half lightAmount=lerp(.65,band*visibility,_Contrast);
                half3 pigment=lerp(_ShadowColor.rgb,_LightColor.rgb,lightAmount);
                half3 color=albedo*(pigment*1.25+SampleSH(n)*.12);
                if (_CourtPaintBounds.z > 0 && _CourtPaintBounds.w > 0)
                    color *= CourtPaving(p.xz);
                #ifdef UNITY_DOTS_INSTANCING_ENABLED
                    float finish = ObjectiveFinish();
                    UNITY_BRANCH if (finish > 0)
                        color = PaintObjective(color,input.paintPosition/3,input.paintNormal,finish);
                #endif
                color=MixFog(color,input.fog);
                if (input.depthRole > 1.5 && _CrowdPunchDisableCameraSceneryTint < .5)
                {
                    half distanceFade = smoothstep(13,56,length(p.xz-_WorldSpaceCameraPos.xz));
                    half luminance = dot(color,half3(.213,.715,.072));
                    half3 distant = lerp(color,luminance.xxx,.12) * half3(.76,.82,.93);
                    color += (distant-color) * (2*distanceFade);
                }
                else if (input.depthRole > .5 && input.depthRole <= 1.5)
                    color *= lerp(half3(.28,.42,.60),half3(1.24,1.15,1.06),smoothstep(.18,.83,band*visibility));
                // Fully fogged scenery must match the horizon after the depth tint.
                return half4(ApplyArenaSceneryHaze(color,p,_SceneryHaze),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex VillageMetaVertex
            #pragma fragment VillageMetaFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MetaAttributes { float4 positionOS:POSITION; float2 uv1:TEXCOORD1; float2 uv2:TEXCOORD2; };
            float4 VillageMetaVertex(MetaAttributes input):SV_POSITION
            {
                return UnityMetaVertexPosition(input.positionOS.xyz,input.uv1,input.uv2);
            }
            half4 VillageMetaFragment():SV_Target
            {
                MetaInput meta=(MetaInput)0; meta.Albedo=_BaseColor.rgb;
                return MetaFragment(meta);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            Varyings ShadowVertex(Attributes input)
            {
                Varyings output=Vertex(input);
                float3 direction=_LightDirection;
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    direction=normalize(_LightPosition-output.positionWS);
                #endif
                output.positionCS=TransformWorldToHClip(ApplyShadowBias(output.positionWS,output.normalWS,direction));
                #if UNITY_REVERSED_Z
                    output.positionCS.z=min(output.positionCS.z,UNITY_NEAR_CLIP_VALUE*output.positionCS.w);
                #else
                    output.positionCS.z=max(output.positionCS.z,UNITY_NEAR_CLIP_VALUE*output.positionCS.w);
                #endif
                return output;
            }
            half4 DepthFragment(Varyings input):SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            half DepthFragment(Varyings input):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipCameraSideScenery(input.positionWS,input.positionCS.xy,_CameraCutaway);
                return input.positionCS.z;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment NormalFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 NormalFragment(Varyings input):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipCameraSideScenery(input.positionWS,input.positionCS.xy,_CameraCutaway);
                half3 n=normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct=PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
    }
}
