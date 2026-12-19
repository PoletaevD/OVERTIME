Shader "MERIDIAN/Player Muzzle Flash"
{
    Properties
    {
        [HideInInspector] _Flash ("Phase, age, energy, plane", Vector) = (0,0,0,0)
        [HideInInspector] _MeridianLabels ("Aperture, quiet, overload, optic", Vector) = (0,0,0,0)
        [HideInInspector] _ChamberInk ("Native chamber", Color) = (.40,.87,.97,1)
        [HideInInspector] _PayloadInk ("Payload inscription", Color) = (.40,.87,.97,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "MERIDIAN Discharge"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend One One, Zero One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Flash;
                float4 _MeridianLabels;
                half4 _ChamberInk;
                half4 _PayloadInk;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                o.uv = uv * 2 - 1;
                return o;
            }

            float Band(float d, float center, float width, float aa)
            {
                return 1 - smoothstep(max(0,width-aa),width+aa,abs(d-center));
            }

            // Cyan instruments and warm heavy chambers get unmistakably different
            // mechanical apertures, rather than the same flare with a tint override.
            float Aperture(float2 p, float r, float theta, float aa, float f)
            {
                float2 a = abs(p);
                float bevel = max(max(a.x,a.y),.7071068*(a.x+a.y));
                float slit = Band(a.x,.36,.069,aa)*(1-smoothstep(.33,.56,a.y));
                float rail = Band(a.x,.23,.041,aa)*(1-smoothstep(.41,.70,a.y));
                if (f < .5) return Band(r,.38,.064,aa)*smoothstep(-.30,.58,cos(theta*3));
                if (f < 1.5) return Band(r,.56,.09,aa)*smoothstep(-.26,.65,cos(theta*3-.8));
                if (f < 2.5) return Band(bevel,.55,.048,aa)*smoothstep(.23,.48,a.y) + rail*.42;
                if (f < 3.5) return Band(max(a.x,.63*a.x+.65*a.y),.42,.056,aa)*smoothstep(.09,.27,a.x);
                if (f < 4.5) return slit;
                if (f < 5.5) return Band(bevel,.61,.094,aa)*smoothstep(.20,.41,max(a.y,a.x*.83));
                if (f < 6.5) return rail*.80 + Band(a.y,.42,.056,aa)*(1-smoothstep(.20,.38,a.x));
                if (f < 7.5) return Band(p.y+p.x*.30,0,.065,aa)*smoothstep(.19,.57,a.x)*(1-smoothstep(.66,.93,a.x));
                if (f > 8.5)
                {
                    // Two offset pressure arcs, rather than a symmetric front-facing reticle.
                    float sweep = theta + .38 * _Flash.x + .39 * _Flash.y;
                    float crescent = Band(r, .43 + .085*sin(sweep), .071, aa)*smoothstep(-.05,.54,cos(sweep));
                    float shard = Band(r, .69 + .048*sin(2*sweep), .034, aa)*smoothstep(.35,.83,-cos(sweep+.28));
                    return crescent + shard*.80;
                }
                float clock = Band(r,.56,.062,aa)*smoothstep(-.25,.25,cos(theta*2+.92));
                return clock + Band(a.x+a.y*.71,.41,.026,aa)*smoothstep(.09,.26,a.x)*.59;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float radius = length(p);
                float theta = atan2(p.y,p.x+.00001);
                float aa = clamp(fwidth(radius)*.70,.015,.11);
                float f = _MeridianLabels.x;
                float age = _Flash.y;
                float core;
                float ink;
                float accent;
                if (_Flash.w < .5)
                {
                    float reach = (f > 6.5 && f < 7.5) ? length(p*float2(.73,1.88)) : radius;
                    core = 1-smoothstep(.045,.35,reach*(1+age*.44));
                    ink = Aperture(p,radius,theta,aa,f)*.87 + exp2(-7.5*radius)*.57;
                    accent = 0;
                }
                else if (_Flash.w < 1.5)
                {
                    float along = .5+.5*p.y;
                    float taper = pow(1-along,1.30);
                    float wobble = (sin(13*along+_Flash.x)*.045 + sin(27*along-_Flash.x)*.028)*along;
                    float d = abs(p.x-wobble);
                    float endcap = smoothstep(0,.12,along)*(1-smoothstep(.63,.99,along));
                    float twin = (f > 3.5 && f < 4.5) || (f > 5.5 && f < 6.5) ? .22*taper : 0;
                    core = (1-smoothstep(.01,.28*taper+.016,abs(d-twin))) * endcap * taper;
                    ink = (1-smoothstep(.07,.66*taper+.022,d))*endcap;
                    accent = Band(d,.41*taper,.061,aa)*endcap*.53;
                }
                else
                {
                    float decay = 1-smoothstep(.18,.93,age);
                    float doublet = Band(radius,.73,.027,aa)*smoothstep(.20,.47,abs(cos(theta*2)));
                    core = 0;
                    ink = Aperture(p,radius,theta,aa,f)*decay*.86;
                    accent = doublet*decay*(.38+.10*_MeridianLabels.z);
                }

                float falloff = 1-smoothstep(.82,1,max(abs(p.x),abs(p.y)));
                half3 pearl = half3(1,.96,.85);
                half3 finish = _ChamberInk.rgb * (ink * .86) + _PayloadInk.rgb*(accent*.68);
                finish += pearl*(core*1.47);
                return half4(finish * (_Flash.z*falloff),0);
            }
            ENDHLSL
        }
    }
}
