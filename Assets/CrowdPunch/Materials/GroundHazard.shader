Shader "CrowdPunch/GroundHazard"
{
    Properties
    {
        _Color ("Color", Color) = (1,.2,.1,.65)
        _Circle ("Circle", Float) = 0
        _Quarry ("Quarry surface", Float) = 0
        _Observatory ("Observatory heated tiles", Float) = 0
        _Necropolis ("Necropolis scorched paving", Float) = 0
        _Canyon ("Canyon scorched sandstone", Float) = 0
        _Vault ("Vault heated frost stone", Float) = 0
        _Citadel ("Citadel heated ash masonry", Float) = 0
        _Phase ("Hazard phase", Float) = 0
        _FootprintSize ("Footprint half size", Vector) = (1,1,0,0)
    }
    SubShader
    {
        // Draw the floor footprint before transparent attacks and their warnings (INFO-004).
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-1" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Circle;
            float _Quarry, _Phase, _Observatory, _Necropolis, _Canyon, _Vault, _Citadel;
            float4 _FootprintSize;
            CBUFFER_END
            Varyings Vert(Attributes v) { Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv; o.fog=ComputeFogFactor(o.positionCS.z); return o; }
            float2 CellHash(float2 p)
            {
                return frac(sin(float2(dot(p,float2(127.1,311.7)),dot(p,float2(269.5,183.3))))*43758.5453);
            }
            float Fracture(float2 p, out float2 nearestCell)
            {
                float2 cell=floor(p), local=frac(p);
                nearestCell=cell;
                float first=100, second=100;
                [unroll] for(int y=-1;y<=1;y++) [unroll] for(int x=-1;x<=1;x++)
                {
                    float2 neighbor=float2(x,y);
                    float2 delta=neighbor+.15+CellHash(cell+neighbor)*.7-local;
                    float d=dot(delta,delta);
                    if(d<first){second=first;first=d;nearestCell=cell+neighbor;}else second=min(second,d);
                }
                return .5*(sqrt(second)-sqrt(first));
            }

            half4 Frag(Varyings v) : SV_Target
            {
                // All ornament stays inside the combat footprint, including on narrow strips.
                float2 q=v.uv*2-1;
                float2 p=q*_FootprintSize.xy;
                float2 clearance=_FootprintSize.xy-abs(p);
                float inside=_Circle>.5 ? _FootprintSize.x-length(p) : min(clearance.x,clearance.y);
                clip(inside);

                float2 cell;
                float seam;
                half3 stone=half3(.115,.17,.19);
                UNITY_BRANCH if (_Quarry>.5 || _Canyon>.5)
                {
                    seam=Fracture(p,cell);
                    stone=_Quarry>.5 ? half3(.12,.21,.19) : half3(.29,.16,.09);
                }
                else
                {
                    float2 tile=float2(1.48,.84);
                    if (_Observatory>.5)
                    {
                        tile=1.2;
                        stone=half3(.085,.215,.21);
                    }
                    if (_Necropolis>.5) stone=half3(.16,.135,.23);
                    if (_Citadel>.5) stone=half3(.21,.14,.155);
                    if (_Vault>.5)
                    {
                        stone=half3(.14,.28,.40);
                        p=float2(p.x+p.y,p.y-p.x)*.707107;
                    }
                    if (_Observatory<.5) p.x+=frac(floor(p.y/tile.y)*.5)*tile.x;
                    cell=floor(p/tile);
                    float2 inset=(.5-abs(frac(p/tile)-.5))*tile;
                    // Cut corners leave small pockets of light at the tile junctions.
                    seam=min(min(inset.x,inset.y),.707107*(inset.x+inset.y-.10));
                }

                bool active=_Phase>1.5;
                bool warning=_Phase>.5 && !active;
                half shade=lerp(.75,1.08,CellHash(cell).x);
                half3 bed=stone*shade;
                half3 joint=stone*.26;
                half3 rim=stone*1.65;
                if (warning)
                {
                    // GROUND-007: use the simulation's pulse across the entire patch.
                    half pulse=saturate((_Color.a-.35)/.25);
                    bed=lerp(stone,half3(.78,.32,.025),.38+.43*pulse)*shade;
                    joint=half3(1,.54,.07)*(.64+.36*pulse);
                    rim=half3(1,.73,.19)*(.76+.24*pulse);
                }
                else if (active)
                {
                    bed=half3(1,.145,.028)*shade;
                    joint=half3(1,.70,.14);
                    rim=half3(1,.86,.38);
                }
                float aa=max(.002,.58*fwidth(seam));
                float width=active?.053:.026;
                half cut=1-smoothstep(width-aa,width+aa,seam);
                half bevel=1-smoothstep(width+.04-aa,width+.04+aa,seam);
                half3 color=lerp(bed,bed*half3(.56,.42,.49),bevel);
                color=lerp(color,joint,cut);

                float edgeAA=max(.002,.58*fwidth(inside));
                float border=min(.16,.28*min(_FootprintSize.x,_FootprintSize.y));
                half key=1-smoothstep(border-edgeAA,border+edgeAA,inside);
                half band=1-smoothstep(.22*border,.22*border+edgeAA,abs(inside-.5*border));
                color=lerp(color,lerp(half3(.042,.026,.057),rim,band),key);
                return half4(MixFog(color,v.fog),.94);
            }
            ENDHLSL
        }
    }
}
