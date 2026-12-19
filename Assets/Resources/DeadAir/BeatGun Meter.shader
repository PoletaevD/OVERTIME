Shader "OVERTIME/BeatGun Meter"
{
    Properties
    {
        _Cue("Calibrated charge, open, silent, visible", Vector) = (0,0,0,0)
        _Result("Response shape, strength, armed", Vector) = (0,0,0,0)
        _Readout("Phase, active, transition", Vector) = (0,0,0,0)
        _Magazine("Pulses, capacity, service, progress", Vector) = (0,6,0,0)
        _ShellPalette("Amber phosphor on R02 instrument", Float) = 0
        _DisplayFocus("Defer timing to HUD", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "MeridianPhosphor"
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Cue;
                float4 _Result;
                float4 _Readout;
                float4 _Magazine;
                float _ShellPalette;
                float _DisplayFocus;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float BoxInk(float2 p, float2 size)
            {
                float2 d = abs(p) - size;
                float dist = max(d.x, d.y);
                return 1.0 - smoothstep(-0.006, 0.012, dist);
            }

            float Diamond(float2 p, float radius)
            {
                float d = abs(p.x) + 1.08*abs(p.y);
                return 1.0 - smoothstep(radius - .008, radius + .008, d);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv - .5;
                float inFrame = BoxInk(uv, float2(.457,.426));
                float edge = inFrame - BoxInk(uv, float2(.438,.399));
                float cells = BoxInk(uv - float2(-.08,-.381), float2(.017,.016));
                cells += step(1.5,_Readout.x) * BoxInk(uv - float2(0,-.381), float2(.017,.016));
                cells += step(2.5,_Readout.x) * BoxInk(uv - float2(.08,-.381), float2(.017,.016));

                float track = BoxInk(uv, float2(.368,.079));
                float inner = BoxInk(uv, float2(.344,.058));
                float d = abs(uv.x);
                float advance = lerp(.319,.021,saturate(_Cue.x));
                float filled = smoothstep(advance - .012, advance + .013, d)
                    * (1-smoothstep(.327,.349,d)) * BoxInk(float2(0,uv.y),float2(.45,.051));
                float ends = BoxInk(float2(d-.347,uv.y),float2(.013,.077));
                float ready = BoxInk(float2(d-.017,uv.y),float2(.013,.073))*_Cue.y;

                // In silence the rhythm is printed as a hollow lozenge in addition to
                // the same ramp. Timing remains legible in grayscale.
                float hollow = (Diamond(uv-float2(0,.252),.096)-Diamond(uv-float2(0,.252),.060))*_Cue.z;
                // Six large cassette lamps sit under the timing rail. Reload fills
                // a service underline; it never replaces the approaching beat display.
                float chamber = (uv.x + .331) * (max(_Magazine.y,1.0) / .662);
                float index = floor(chamber);
                float slots = step(0.0,index) * (1.0-step(_Magazine.y,index));
                float pip = BoxInk(float2((frac(chamber)-.5)*.11, uv.y+.257),float2(.037,.028))*slots;
                float good = pip * (1.0-step(_Magazine.x,index)) * (1.0-_Magazine.z);
                float bar = BoxInk(uv - float2(0.0,-.321),float2(.33,.010));
                float refill = bar * step(uv.x, -.33 + .66*_Magazine.w) * _Magazine.z;
                float standby = BoxInk(float2(abs(uv.x)-.048,uv.y),float2(.015,.057))*_Readout.z;
                float2 res = uv-float2(0,.238);
                float success = (Diamond(res,.083)-Diamond(res,.045))*step(.5,_Result.x)*(1-step(1.5,_Result.x));
                float early = 0.0;
                float late = 0.0;
                float miss = 0.0;
                if (_Result.x > 1.5 && _Result.x < 2.5)
                {
                    early = BoxInk(float2(res.x,res.y+.85*abs(res.x)-.03),float2(.085,.021));
                }
                else if (_Result.x > 2.5 && _Result.x < 3.5)
                {
                    late = BoxInk(float2(res.x,res.y-.85*abs(res.x)+.03),float2(.085,.021));
                }
                else if (_Result.x > 3.5)
                {
                    miss = BoxInk(float2(abs(res.x)-.073,res.y),float2(.03,.017));
                }

                float amber = saturate(_ShellPalette);
                float3 copper = lerp(float3(.78,.45,.24), float3(1,.70,.29), amber);
                float3 ice = lerp(float3(.25,.68,.62), float3(1,.59,.13), amber);
                float3 ink = lerp(ice,copper,_Cue.z);
                float brightness = lerp(.52,.90,_Cue.x)*lerp(.42,1.0,_Result.z);
                float3 rgb = lerp(float3(.014,.028,.033),float3(.035,.013,.012),amber)
                    + inFrame*lerp(float3(.018,.021,.029),float3(.045,.018,.010),amber);
                rgb += edge * lerp(float3(.052,.13,.14),float3(.21,.093,.027),amber);
                rgb += (track-inner+ends)*lerp(float3(.087,.19,.19),float3(.28,.11,.029),amber)*_Readout.y;
                rgb += cells*lerp(float3(.083,.12,.19),ice,.55) * _Readout.y;
                rgb += pip * float3(.075,.105,.115) * _Readout.y;
                rgb += good * lerp(float3(.36,.77,.70),float3(.92,.66,.23),amber) * _Readout.y;
                rgb += refill * float3(.70,.40,.96) * _Readout.y;
                rgb += (filled*.86+ready*.28) * ink * brightness * _Cue.w;
                rgb += hollow * copper * .81 * _Cue.w * (1-.82*_Result.y);
                rgb += standby * float3(.22,.31,.38);
                rgb += (success*float3(.48,.84,.72) + (early+late+miss)*float3(.70,.40,.22))*_Result.y;

                // Under the focused HUD, keep only the cassette and service line.
                // The bottom edge stays unlit behind the EDGE controls.
                float sheen = smoothstep(-.18,.58,uv.y - .26*uv.x);
                float3 glass = lerp(float3(.004,.007,.014),float3(.018,.028,.048),sheen);
                glass += (pip*float3(.015,.018,.024) + good*float3(.11,.066,.021)
                    + refill*float3(.072,.043,.14)) * _Readout.y;
                return half4(lerp(saturate(rgb),glass,_DisplayFocus),1.0);
            }
            ENDHLSL
        }
    }
}
