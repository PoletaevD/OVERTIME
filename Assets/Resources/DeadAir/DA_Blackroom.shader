Shader "Overtime/DeadAir/Blackroom architecture"
{
    Properties
    {
        _VenueKind("Finish",Float)=0
        _HouseLamp("Gel A",Color)=(.23,.12,.92,1)
        _HouseGel("Gel B",Color)=(.77,.12,.66,1)
        _HouseOrder("Transport",Vector)=(0,0,0,0)
        _NightWeights("Sub-basement / After hours / Velvet",Vector)=(1,0,0,0)
        [HideInInspector] _StagePoolA("Key aim/strength",Vector)=(0,0,0,0)
        [HideInInspector] _StagePoolB("Backlight aim/strength",Vector)=(0,0,0,0)
        [HideInInspector] _StagePoolC("Left practical aim/strength",Vector)=(0,0,0,0)
        [HideInInspector] _StagePoolD("Right practical aim/strength",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags {"RenderType"="Opaque" "Queue"="Geometry+2" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Name "Anodised acoustic skin"
            Tags {"LightMode"="SRPDefaultUnlit"}
            ZWrite On Cull Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _HouseLamp,_HouseGel,_HouseOrder,_NightWeights;
                float4 _StagePoolA,_StagePoolB,_StagePoolC,_StagePoolD;
                float _VenueKind;
            CBUFFER_END
            struct V {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 tint:COLOR;};
            struct O {float4 p:SV_POSITION;float3 obj:TEXCOORD0;float3 world:TEXCOORD1;
                float2 uv:TEXCOORD2; half3 n:TEXCOORD3; half4 tint:COLOR;};
            O Vert(V i)
            {
                O o;
                o.p=TransformObjectToHClip(i.p.xyz);
                o.obj=i.p.xyz;o.world=TransformObjectToWorld(i.p.xyz);
                o.uv=i.uv;o.n=TransformObjectToWorldNormal(i.n);o.tint=i.tint;
                return o;
            }
            float flare(float x,float e) {return 1-smoothstep(e,e+.05,x);}
            float spot(float3 dir,float3 seat,float near,float far)
            {
                return smoothstep(near,far,dot(dir,normalize(seat)));
            }
            float3 NightPools(float3 n)
            {
                float3 mix = _NightWeights.xyz;
                float drift = 1.0 + _HouseOrder.x*.053 + _HouseOrder.w*.11;
                // 01: a single blue cut behind the stage and three decidedly local blue niches.
                float blue = spot(n,float3(.43,-.35,.72),.925,.992)*.031 +
                    spot(n,float3(-.72,.05,.54),.969,.997)*.012 +
                    spot(n,float3(.68,.30,.31),.957,.997)*.010 +
                    spot(n,float3(-.19,.51,-.47),.955,.996)*.011;
                // 03: amber coves are tucked very low in the ribs; ceiling is cold/quiet.
                float lamp = spot(n,float3(-.56,-.52,.62),.982,.999) +
                    spot(n,float3(.57,-.56,.60),.981,.999) +
                    spot(n,float3(0,-.69,.75),.981,.999)*.64 +
                    spot(n,float3(-.80,-.50,-.31),.985,.999)*.62 +
                    spot(n,float3(.81,-.50,-.31),.984,.999)*.59 +
                    // Real camera aims above the low coves in open play. Put small warm
                    // returns into opposite gallery mouths, leaving the ceiling and core dark.
                    spot(n,float3(.43,.24,.74),.958,.996)*.68 +
                    spot(n,float3(-.57,.14,.67),.952,.997)*.77 +
                    spot(n,float3(.54,.30,-.61),.963,.997)*.49 +
                    spot(n,float3(-.63,.24,-.58),.966,.997)*.53;
                // 02: warm back-wall shoulders frame a negative dark plum window around glass.
                float velvet = spot(n,float3(.38,-.50,.72),.955,.998) +
                    spot(n,float3(-.39,-.47,.74),.946,.999)*.69 +
                    spot(n,float3(.58,.47,-.30),.969,.998)*.43;
                float3 cBlue = float3(.064,.36,.91)*blue*drift;
                float3 cAmber = float3(.91,.39,.091)*lamp*.055 +
                    float3(.074,.16,.35)*spot(n,float3(.25,.68,.49),.86,.996)*.013;
                float3 cVelvet = float3(.72,.035,.238)*velvet*.046*drift +
                    float3(.12,.066,.30)*spot(n,float3(-.36,.26,-.54),.88,.994)*.017;
                return mix.x*cBlue + mix.y*cAmber + mix.z*cVelvet;
            }
            float Projector(float3 n,float4 seat,float outer,float inner)
            {
                float beam = smoothstep(outer,inner,dot(n,seat.xyz));
                return beam*beam*seat.w;
            }

            // This is narrow scattering from one production scene-head aim, not a phase hue
            // multiply. Shadow bars are projected behind the corresponding built relief.
            float3 MovingKey(float3 n,float3 surface)
            {
                float pa=Projector(n,_StagePoolA,.91,.995);
                float pb=Projector(n,_StagePoolB,.912,.994);
                float pc=Projector(n,_StagePoolC,.951,.998);
                float pd=Projector(n,_StagePoolD,.956,.998);
                float az=atan2(n.x,n.z)/6.283185+.5;
                float elevation=asin(clamp(n.y,-1.0,1.0))/3.141593+.5;
                float shadowA=smoothstep(.018,.138,abs(frac(az*12.0+_StagePoolA.x*.47)-.5));
                float shadowB=smoothstep(.021,.116,abs(frac(elevation*5.0+_StagePoolB.y*.53)-.50));
                float casing = max(.13,abs(dot(surface,n)));
                float leftShade=.62+.38*smoothstep(.04,.31,abs(frac(az*12.0-.16)-.5));
                float rightShade=.62+.38*smoothstep(.04,.31,abs(frac(az*12.0+.16)-.5));
                float3 amber=lerp(_HouseLamp.rgb,float3(.90,.34,.074),_NightWeights.y*.62);
                float3 metals= _HouseLamp.rgb*(pa*(.24+.76*shadowA)+pb*(.19+.81*shadowB)) +
                    amber*(pc*leftShade+pd*rightShade);
                return metals*(.44+.56*casing);
            }

            half4 Frag(O i) : SV_Target
            {
                float3 n = SafeNormalize(i.obj);
                float3 weights = _NightWeights.xyz;
                float3 pockets = NightPools(n);
                float3 inWorld = SafeNormalize(i.n);
                float3 inObject = SafeNormalize(TransformWorldToObjectDir(inWorld));
                float3 key = MovingKey(n,inObject);
                if(_VenueKind<.5)
                {
                    float longitude=atan2(n.x,n.z)*(1./6.283185)+.5;
                    float latitude=asin(clamp(n.y,-1.0,1.0))/3.141593+.5;
                    // Large charcoal coffer panels. Broad bevel gradient, fine
                    // ceramic joints, small dampers rather than distracting grit.
                    float2 panel=float2(longitude*24.0,latitude*12.0);
                    panel.x+=floor(panel.y+1e-4)*.50;
                    float2 f=frac(panel);
                    float edge=min(min(f.x,1-f.x),min(f.y,1-f.y));
                    float df=max(.002,min(.029,fwidth(edge)));
                    float grout=1-smoothstep(.018-df,.025+df,edge);
                    float bevel=1-smoothstep(.040,.126,edge);
                    float gasket=flare(abs(edge-.047),.010);
                    float cell=frac(17.134*frac(floor(panel.x)*.118181)+.27*floor(panel.y));
                    float graze=.5+.5*cos((longitude-.18)*6.283185)*cos(n.y*1.7);
                    float3 graphite = float3(.0028,.0048,.0090)*weights.x +
                        float3(.0033,.0045,.0067)*weights.y + float3(.0067,.0034,.0080)*weights.z;
                    float wells = smoothstep(.12,.91,-n.y);
                    float3 deck = float3(.002,.006,.010)*weights.x + float3(.005,.003,.001)*weights.y +
                        float3(.007,.0015,.004)*weights.z;
                    // Nearly-black vessel. A thin seal and shaded bevel imply form without a light grid.
                    // Fine perforation on selected trays. Mip it into the material as the
                    // camera runs along the sphere to suppress sparkle from distant tiling.
                    float2 perforation = (panel+float2(0,cell*.173))*float2(8,9);
                    float holes = 1-smoothstep(.135,.285,length(frac(perforation)-.5));
                    holes *= 1-smoothstep(.12,.48,max(fwidth(perforation.x),fwidth(perforation.y)));
                    float metal = .83+cell*.15+bevel*.52+graze*.35;
                    float3 body = (graphite+deck*wells)*metal +
                        pockets*(.83+bevel*.27) + key*(.62+bevel*.45);
                    body *= 1-holes*(cell>.39?.37:0.)*(.25+.75*smoothstep(.05,.13,edge));
                    body=lerp(body,body*.37,grout*.71);
                    body+=(_HouseGel.rgb*.0026)*gasket*(.6+.4*graze);
                    return half4(body,1);
                }

                float3 normal=SafeNormalize(i.n);
                float3 eye=SafeNormalize(GetCameraPositionWS()-i.world);
                float facing=abs(dot(normal,eye));
                float rim=.33+.67*pow(saturate(1-facing),2.4);
                float center=1-smoothstep(.29,.50,abs(i.uv.y-.5));
                if (_VenueKind>=1.5 && _VenueKind<2.5)
                {
                    float warmth=step(.51,i.tint.r);
                    float3 guide=lerp(float3(.032,.21,.53),float3(.78,.32,.11),warmth);
                    return half4(lerp(i.tint.rgb*(.035+.038*rim), guide*(.016+.070*center),saturate(i.tint.a)),1);
                }
                if(_VenueKind>=2.5)
                {
                    float d = min(min(i.uv.x,1-i.uv.x),min(i.uv.y,1-i.uv.y));
                    float face = smoothstep(.015,.16,d);
                    float grain = cos((i.uv.y*.73+i.uv.x*.27)*78.0)*.07+.92;
                    grain = lerp(grain,.92,saturate(fwidth(i.uv.y)*27.0));
                    float3 steel = i.tint.rgb*(.028+.058*face)*grain;
                    float facet=abs(dot(inObject,n));
                    // Raked bevel and dark reverse on the built surfaces, with the
                    // working phosphor accents kept on the actors rather than here.
                    steel += key*(.47+.61*facet)*(1.02-.32*face) + pockets*.38;
                    float notch=smoothstep(.39,.8,1.0-abs(2*i.uv.x-1.0));
                    float3 led = (_HouseLamp.rgb*.084+_HouseGel.rgb*.021)*notch*center+steel*.77;
                    return half4(lerp(steel,led,i.tint.a*.62),1);
                }
                float3 steel=i.tint.rgb*(.037+.036*rim)+pockets*(.39+.40*rim)+key*(.42+.30*rim);
                // Skip most rails: only short recessed service seals catch light. Geometry remains readable.
                float strip = spot(n,float3(0,-.56,.83),.51,.91)*.83 +
                              spot(n,float3(0,.27,-.88),.72,.97)*.27;
                float3 slit=steel*.45 + (_HouseLamp.rgb*.055+_HouseGel.rgb*.016)*strip*(.26+.74*center);
                return half4(lerp(steel,slit,saturate(i.tint.a)*.88),1);
            }
            ENDHLSL
        }
    }
}
