Shader "Hidden/CrowdPunch/EmberCrown"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/CrowdPunch/Shaders/Cel/CourtBoundary.hlsl"
        float4 _Ember; // sky, blend, scaled clock, standards
        static const float3 Brass=float3(1.05,.48,.105);
        static const float3 Gold=float3(1.55,.873,.266);
        static const float3 Coals=float3(1.8,.389,.044);

        float Hash(float2 p)
        {
            float3 h=frac(p.xyx*float3(.1031,.1030,.0973));
            h+=dot(h,h.yzx+33.33);
            return frac((h.x+h.y)*h.z);
        }

        float Noise(float2 p)
        {
            float2 i=floor(p), f=smoothstep(0,1,frac(p));
            return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
        }

        float Band(float d, float width, float aa)
        {
            return 1-smoothstep(width-aa,width+aa,abs(d));
        }

        // Match the drifting banks of ash across masonry, cloth and fire. Never grade by eye distance.
        float3 Ash(float3 c, float3 p, float outside)
        {
            float2 uv=(p.xz-float2(1.17,.23)*_Ember.z)*float2(.061,.098);
            float drift=Noise(uv)+.24*Noise(uv*2.7);
            float low=1-smoothstep(-1.6,1.3+drift*4.9,p.y);
            float density=.092*smoothstep(1.51,13,outside)+.3*smoothstep(19,63,outside);
            density+=low*(.16+.38*smoothstep(.35,.91,drift))*smoothstep(1.55,9,outside);
            float3 smoke=lerp(float3(.163,.093,.198),float3(.602,.204,.167),drift*.8);
            return lerp(c,smoke,min(.85,density));
        }

        // Three points, cut shoulders and a detached base, shared by the gate and cloth.
        float Crown(float2 p, float aa)
        {
            float x=abs(p.x);
            float top=max(.68-1.6*x,1.08*x-.35);
            float edge=max(x-.83-.26*p.y,max(p.y-top,-p.y-.27));
            float base=abs(p.y+.47)-.075;
            return 1-smoothstep(-aa,aa,min(edge,max(base,x-.72)));
        }
        ENDHLSL
        Pass
        {
            Name "Ashen Crown Citadel"
            Stencil { Ref 4 ReadMask 4 WriteMask 0 Comp NotEqual Pass Keep }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Assets/CrowdPunch/Shaders/Cel/SceneryHighlights.hlsl"
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _CourtPaint, _Sites, _Gates[7], _Towers[14];
            float4 _Fortress, _Throne, _Rocks[12], _RockTurn;
            int _RockCount;

            float3 Sunset(float3 ray)
            {
                float3 sky=lerp(float3(1.68,.584,.131),float3(.935,.159,.119),smoothstep(.025,.31,ray.y));
                sky=lerp(sky,float3(.118,.054,.209),smoothstep(.19,.62,ray.y));
                float disk=length(ray-normalize(float3(-.442,.308,1)));
                sky+=float3(.98,.409,.09)*exp2(-disk*9);
                sky=lerp(sky,SCENERY_LIGHT(float3(2.1,1.54,.713), 1.42),Band(disk,.102,.002));
                float2 uv=ray.xz*4.2+float2(-.023,.008)*_Ember.z;
                float plume=Noise(uv+ray.y*float2(0,15))+.38*Noise(uv*2+ray.y*float2(0,37));
                float bank=plume+ray.y*.46;
                sky=lerp(sky,float3(.47,.092,.146),.63*smoothstep(.88,.9,bank));
                sky=lerp(sky,float3(.208,.066,.153),.55*smoothstep(.998,1.022,bank));
                return sky+.31*Gold*Band(bank-.88,.012,.014);
            }

            // A broken volcanic ridge with wedges of molten rock draining from the crater lips.
            float3 Range(float3 p)
            {
                float2 local=p.xz-_Court.xy;
                float u=atan2(local.x,local.y)*(9/PI)+.37;
                float k=floor(u);
                float x=frac(u)-.5;
                float form=Hash(k.xx);
                float summit=14+form*7;
                float h=p.y+1.12;
                float lip=.046+.081*form;
                float d=max(0,abs(x)-lip);
                float ridge=lerp(summit,6,saturate(d/(.5-lip)))+.36*sin(u*43);
                float3 rock=lerp(float3(.112,.046,.121),float3(.284,.067,.117),step(0,x));
                float fold=abs(frac(x*5+.021*h*sign(x))-.5);
                rock*=.75+.39*step(.22,fold);
                float2 uv=float2(u*19,h*.18);
                float phase=k*4.77;
                float stream=abs(x+.043*sin(h*.47+phase)+.014*sin(h*1.63+phase));
                float lava=Band(stream,.008+.0011*h,.006)+Band(h-ridge,.39,.12)*step(abs(x),lip);
                float flow=Noise(uv+float2(0,_Ember.z*.65));
                rock+=SCENERY_LIGHT(Coals, 1 + .82 * flow)*(.31+.55*flow)*saturate(lava)*smoothstep(5,14,h)*smoothstep(.15,.55,form);
                rock+=float3(.287,.034,.019)*exp2(-abs(h-ridge)*.38);
                rock=lerp(float3(.345,.099,.149),rock,smoothstep(0,14,h));
                return lerp(rock,Sunset(normalize(p-_WorldSpaceCameraPos)),smoothstep(ridge-.13,ridge+.13,h));
            }

            float3 Paving(float3 c, float2 p, float aa)
            {
                float2 size=float2(7.4,4.35);
                float2 cell=p/size;
                cell.x+=frac(.5*floor(cell.y));
                float2 local=(frac(cell)-.5)*size;
                float2 gap=size*.5-abs(local);
                float dye=Hash(floor(cell));
                float grain=Noise(p*2.1);
                float bevel=min(min(gap.x,gap.y),.707*(gap.x+gap.y-.34));
                bevel+=.074*(grain-.5);
                float sun=step(0,gap.x<gap.y ? -local.x : local.y);
                float fade=1-smoothstep(.084,.225,aa);
                c*=.936+.128*dye+.044*(grain-.5);
                c*=1-fade*(.38*Band(bevel,.057,aa)+.133*(1-sun)*Band(bevel-.139,.089,aa));
                c+=float3(.127,.083,.051)*fade*sun*Band(bevel-.132,.045,aa);
                // Small corner fasteners are part of the stones, never a central emblem.
                float stud=length(gap-float2(.38,.34));
                float rivet=1-smoothstep(.042,.095,aa);
                c*=1-.32*rivet*Band(stud,.104,aa);
                return c+float3(.151,.079,.031)*rivet*Band(stud,.066,aa);
            }

            float3 Ribbon(float along, float h, float aa)
            {
                float x=abs(frac(along/6+.5)-.5)*3;
                float3 stripe=lerp(float3(.148,.017,.041),float3(.57,.043,.053),saturate(h*.58+.5));
                stripe=lerp(stripe,Brass,Band(abs(h)-.847,.057,aa));
                float chevron=abs(x-.85)+.32*h;
                stripe=lerp(stripe,Brass*.82,Band(chevron-.29,.055,aa)*Band(h,.45,aa));
                float kite=1.69*x+abs(h);
                stripe=lerp(stripe,Brass,Band(kite,.618,aa));
                stripe=lerp(stripe,float3(.106,.022,.053),Band(kite,.408,aa));
                return lerp(stripe,Gold,Band(kite,.217,aa));
            }

            float3 Court(float3 c, float2 p, float edge, float along, float aa)
            {
                if (_CourtPaint.x>0)
                {
                    float2 uv=(p-float2(1.31,.45)*_Ember.z)*.049;
                    float cloud=Noise(uv)+.25*Noise(uv*2.5);
                    float shade=.42*smoothstep(.51,.89,cloud)+.72*(1-smoothstep(1.4,12,edge));
                    float3 warm=c*float3(1.61,1.32,1.28)+float3(.153,.113,.115);
                    float3 cool=c*float3(.824,.81,1.36)+float3(.058,.058,.103);
                    c=lerp(warm,cool,saturate(shade));
                }
                if (_CourtPaint.y>0) c=Paving(c,p,aa);
                if (_CourtPaint.z>0 && edge<3)
                {
                    float h=(edge-1.14)*1.24;
                    c=lerp(c,Ribbon(along,h,aa),.68*Band(h,1,aa));
                    c=lerp(c,Brass,.61*Band(edge-2.19,.049,aa));
                }
                return c;
            }

            float3 Masonry(float3 c, float3 p, float edge, float along, float aa)
            {
                if (edge<.035)
                {
                    float seam=abs(frac(along/6)-.5)*6;
                    float3 wall=c*float3(.94,.82,1.28)+float3(.042,.032,.066);
                    float3 cap=c*float3(1.79,1.42,1.55)+float3(.147,.087,.067);
                    wall=lerp(wall,Ribbon(along,(p.y+.099)*2.1,aa),Band(p.y+.099,.483,aa));
                    wall=lerp(wall,cap,smoothstep(.521,.604,p.y));
                    wall=lerp(wall,Brass,.75*Band(p.y-.556,.033,aa));
                    return wall*(1-.39*Band(seam,.068,aa)+.16*Band(seam-.131,.038,aa));
                }
                if (p.y>1.46) return c;
                bool cover=false;
                for (int i=0;i<_RockCount;i++)
                {
                    float4 r=_Rocks[i];
                    float2 delta=p.xz-r.xy;
                    // Opposing banks in 73 turn inwards. Test in local space so their
                    // empty corners do not catch the colour of the neighbouring rock.
                    float s=-sign(r.x)*_RockTurn.y;
                    float2 q=_RockTurn.x*delta+s*float2(-delta.y,delta.x);
                    if (all(abs(q)<r.zw+.08)) { cover=true; break; }
                }
                if (!cover) return c;
                float y=p.y+.132*sin(p.z*1.26+p.x)+.062*sin(p.x*3);
                float3 base=c*float3(.54,.54,1.14)+float3(.017,.018,.047);
                float3 top=c*float3(1.79,1.24,1.52)+float3(.148,.061,.071);
                float3 rock=lerp(base,top,smoothstep(.16,.237,y));
                return rock+float3(.145,.055,.022)*Band(y-.114,.037,aa);
            }

            float2 Local(float2 p, float4 site)
            {
                float s,c;
                sincos(site.w,s,c);
                return mul(float2x2(c,-s,s,c),p-site.xy);
            }

            float3 Gate(float3 c, float3 p, float4 site, float aa)
            {
                float2 q=Local(p.xz,site);
                float w=site.z;
                float2 uv=float2(abs(q.x),p.y+1.12)/w;
                float a=aa/w;
                if (uv.x>.957 || q.y< -1.32 || q.y>w*.957) return c;
                if (uv.y>1.515) return Brass+Gold*.31;
                float arch=length(float2(uv.x,max(0,uv.y-.593)));
                if (q.y<-.205 || arch>.5)
                {
                    float3 trim=c;
                    if (uv.y>1.4) trim*=.64;
                    if (uv.x<.134 && uv.y>1.08 && q.y<-.4)
                    {
                        float jewel=uv.x+abs(uv.y-1.278)*.614;
                        trim=lerp(Brass,float3(.34,.012,.029),Band(jewel,.081,a));
                        trim=lerp(trim,Gold,Band(jewel,.042,a));
                    }
                    float lines=Band(arch-.562,.016,a)+Band(arch-.811,.009,a)+Band(uv.y-1.397,.017,a);
                    return lerp(trim,Brass,saturate(lines));
                }
                float3 iron=float3(.034,.021,.057)+.14*c;
                float slats=abs(frac(uv.x*9)-.5);
                iron+=.035*step(.29,slats);
                iron=lerp(iron,Brass,Band(arch-.449,.013,a));
                float seal=Crown(float2(uv.x,uv.y-.749)*3.94,a*3.94);
                float ribs=Band(uv.x-.347,.012,a)*step(uv.y,.821)+Band(uv.x,.008,a)*step(uv.y,.523);
                return lerp(iron,Gold,saturate(seal+ribs))+.098*Coals*Band(uv.y-.751,.19,.28);
            }

            float3 Stronghold(float3 c, float3 p, float aa)
            {
                float h=p.y+1.12;
                if (h<.04) return c*float3(.99,.52,.79)+float3(.099,.041,.092);
                float3 slate=c*float3(.73,.61,1.19)+float3(.021,.017,.05);
                float2 local=p.xz-_Court.xy;
                float2 margin=abs(local)-_Fortress.xy;
                if (all(margin<16.1))
                {
                    // Compare both inner wall planes. Testing reconstructed depth against
                    // the return plane itself made its last two metres switch faces.
                    float2 faces=margin-float2(12,14);
                    bool side=faces.x>faces.y;
                    float face=max(faces.x,faces.y);
                    float cap=local.y<0 && !side?3.2:5.4;
                    if (face<-.29)
                    {
                        if (h>cap+.99 || c.r>c.g*1.98) return Brass;
                        return slate*1.31+float3(.024,.012,.014);
                    }
                    if (h>cap-.021) return c*1.14+float3(.111,.051,.056);
                    if (abs(face)<.05)
                    {
                        float along=side?local.y:local.x;
                        float bays=side?_Fortress.z:_Fortress.w;
                        float pitch=2*(side?_Fortress.y+4:_Fortress.x+6)/bays;
                        float bay=frac(along/pitch+.5*(bays-1));
                        float x=abs(bay-.5);
                        // Leave the first five metres for the pier and its moving banner.
                        if (pitch>17) x=min(x,abs(x-.181));
                        x*=22;
                        float slot=Band(x+max(0,h-3.23)*.77,.237,aa)*smoothstep(1.43,1.59,h);
                        float heat=.57+.111*sin(_Ember.z*1.72+floor(along*.25));
                        slate=lerp(slate,SCENERY_LIGHT(Coals, 1.51)*heat,slot*step(h,cap-.4));
                        slate=lerp(slate,Brass,.68*Band(h-cap+.51,.066,aa));
                    }
                    return slate;
                }
                if (_Throne.z>0)
                {
                    float2 seat=abs(p.xz-_Throne.xy);
                    if (seat.x<8.6 && seat.y<6.1)
                    {
                        if (h>17.09 || (seat.x>4.18 && h>5.09)) return Brass;
                        if (h>5 && seat.x<4.2)
                            return lerp(slate,float3(.43,.025,.048),Band(seat.x,3.8,aa));
                        return slate;
                    }
                }
                for (int i=0;i<(int)_Sites.x;i++)
                {
                    float4 gate=_Gates[i];
                    if (all(abs(p.xz-gate.xy)<gate.z*1.35)) slate=Gate(slate,p,gate,aa);
                }
                for (int j=0;j<(int)_Sites.y;j++)
                {
                    float4 site=_Towers[j];
                    float2 q=abs(p.xz-site.xy)/site.z;
                    if (max(q.x,q.y)>.39) continue;
                    float u=min(q.x,q.y);
                    float v=h/site.z;
                    float a=aa/site.z;
                    float3 tower=slate*.74;
                    float windows=Band(abs(u-.14)+max(0,v-.66)*.87,.043,a)*smoothstep(.42,.46,v);
                    float lintel=Band(v-.757,.014,a)+Band(v-.92,.007,a);
                    tower=lerp(tower,Brass,saturate(lintel));
                    return lerp(tower,SCENERY_LIGHT(lerp(Coals,Gold,smoothstep(.43,.69,v)), 1.32),windows);
                }
                return slate;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv=input.texcoord;
                half4 source=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv);
                float z=SampleSceneDepth(uv);
                float depth=LinearEyeDepth(z,_ZBufferParams);
                #if !UNITY_REVERSED_Z
                    z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
                #endif
                float3 p=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP);
                float along;
                float edge=Boundary(p.xz,along);
                // Boundary uses a five-metre repeat on the boss ring. The citadel ribbon uses six.
                if (_Court.w>0) along*=1.2;
                float aa=clamp(depth/_ScaledScreenParams.y*1.17,.012,.33);
                float3 c=source.rgb;
                if (depth>=.999*_ProjectionParams.z)
                {
                    if (_Ember.x>0) c=Sunset(normalize(p-_WorldSpaceCameraPos));
                }
                else if (edge< -1.51)
                {
                    if (_Ember.x>0)
                    {
                        // Follow the fourth-power outline of the saved volcanic skyline,
                        // independent of the playable wall and the length of the route.
                        float2 r=(p.xz-_Court.xy)/(_Fortress.xy+48);
                        bool cliff=dot(r*r,r*r)>1 && p.y>-.99;
                        c=cliff?Range(p):Ash(Stronghold(c,p,aa),p,-edge);
                    }
                }
                else if (edge>0 && abs(p.y+1)<.024)
                    c=Court(c,p.xz,edge,along,aa);
                else if (_CourtPaint.w>0 && p.y>=-1.03)
                    c=Masonry(c,p,edge,along,aa);
                return half4(lerp(source.rgb,c,_Ember.y),source.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Royal standards"
            ZTest LEqual ZWrite On Cull Back Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Gust
            #pragma fragment Pigment
            #include_with_pragmas "Assets/CrowdPunch/Shaders/Cel/SceneryHighlights.hlsl"
            #include "Assets/CrowdPunch/Shaders/Cel/SceneryCutaway.hlsl"
            struct Vertex { float3 position : POSITION; float4 motion : TEXCOORD0; half4 color : COLOR; };
            struct Surface { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; half4 color : COLOR; float2 uv : TEXCOORD1; };

            Surface Gust(Vertex v)
            {
                Surface o;
                float3 p=v.position;
                float t=_Ember.z;
                float4 m=v.motion;
                if (m.w>0)
                {
                    float s,c;
                    sincos(m.z,s,c);
                    float phase=t*3.47-m.y*5.41+dot(p.xz,float2(.28,.11));
                    float fold=.5+.5*sin(phase+m.x*8);
                    float push=.158+.08*sin(phase)+.073*fold;
                    // Free ends billow away from the curtain and lift as the cloth bends.
                    p.xz+=(float2(-s,-c)*push+float2(c,-s)*(.049*sin(phase*.82)))*m.y*m.w;
                    p.y+=m.w*m.y*(push*push*.81+.025*fold);
                }
                if (m.w<0)
                {
                    float sway=t*5.33+m.z;
                    float flutter=.35*sin(sway+5*m.y)+.136*sin(sway*1.73-m.y);
                    p.xz+=m.y*float2(.46*m.y+flutter,.213*sin(sway*.76));
                    p.y+=m.y*(.34*sin(sway*1.75)+.17*sin(m.x*2+sway*2.7)*(1-m.y));
                }
                o.clipPos=TransformWorldToHClip(p);
                o.world=p;
                o.uv=m.xy;
                o.color=half4(v.color.rgb,m.w);
                return o;
            }

            half4 Pigment(Surface i) : SV_Target
            {
                float3 n=normalize(cross(ddy(i.world),ddx(i.world)));
                ClipCameraSideScenery(i.world,i.clipPos.xy,1);
                float key=dot(n,float3(-.69,.55,-.46));
                float3 c=i.color.rgb*(.62+.51*step(.117,key));
                if (i.color.a>0)
                {
                    float2 uv=i.uv;
                    float side=abs(uv.x-.5);
                    float aa=clamp(fwidth(uv.x),.006,.081);
                    float2 sigil=(uv-float2(.5,.437))*float2(3.21,-6.27);
                    float trim=Band(max(side-.423,uv.y-.922),.018,aa*.72);
                    float crest=Crown(sigil,aa*2.1);
                    float fold=.53+.47*smoothstep(-.37,.64,key);
                    c=lerp(float3(.383,.009,.031),float3(.962,.036,.038),1-uv.y);
                    c=lerp(c,Gold,saturate(trim+crest))*fold;
                }
                else if (i.color.a<0)
                    c=SCENERY_LIGHT(i.color.rgb, 1.4)*(.98+.185*step(.21,key));
                float along;
                if (_Ember.x>0) c=Ash(c,i.world,-Boundary(i.world.xz,along));
                return half4(c,_Ember.y);
            }
            ENDHLSL
        }
    }
}
