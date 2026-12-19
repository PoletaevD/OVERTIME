Shader "MERIDIAN/Dead Air Violet Discharge"
{
    Properties
    {
        [HideInInspector] _ShotWave ("Sheet / phase / reduced / silent", Vector) = (0,0,0,0)
        [HideInInspector] _ShotPeak ("Linear purple HDR", Vector) = (4.85,.29,9.20,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" }
        Pass
        {
            Name "BeatGun phase-locked emission"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _ShotWave, _ShotPeak;
            CBUFFER_END

            struct Attributes { float3 xyz : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                if (_ShotWave.x > .5)
                {
                    float3 center = TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                    float width = length(TransformObjectToWorldDir(float3(1,0,0),false));
                    float2 xy = (v.uv-.5)*width;
                    o.clip = mul(GetViewToHClipMatrix(), float4(center+float3(xy,0),1));
                }
                else
                    o.clip = TransformObjectToHClip(v.xyz);
                o.uv = v.uv;
                return o;
            }

            float Stroke(float d, float halfWidth)
            {
                float aa = min(.078,max(.005,fwidth(d)*.69));
                return 1-smoothstep(max(0,halfWidth-aa),halfWidth+aa,abs(d));
            }

            float Gate(float d, float a, float b)
            {
                float aa = min(.095, max(.009,fwidth(d)*.72));
                return smoothstep(a-aa,a+aa,d)*(1-smoothstep(b-aa,b+aa,d));
            }

            float4 Etch(float core, float shoulder, float glow, float carbon, float fade)
            {
                // Dark keyline and violet midtone survive an SDR / bloom-off display.
                // Write unclamped linear HDR in a very narrow filament for the
                // default URP prefilter. Do not light the room to manufacture bloom.
                float3 purple = float3(.46,.057,.85);
                float3 rose = float3(.77,.10,.65);
                float high = core * (0.73+0.27*core);
                float3 ink = _ShotPeak.rgb * high + shoulder * purple * .52 + glow * rose * .40;
                float alpha = min(.94, (.89*core + .67*shoulder + .26*glow + .69*carbon)*fade);
                return float4(ink*fade,alpha);
            }

            float4 RayStamp(float2 uv, float age)
            {
                float along = uv.x;
                float across = uv.y*2-1;
                float cool = 1-smoothstep(.04,1,age);
                float wall = Gate(along,0,1);
                float spine = Stroke(across,.116)*wall;
                float bed = Stroke(across,.31)*wall;
                float carbon = Stroke(across,.64)*wall;
                float glow = Stroke(across,.62)*wall*.81;
                float shoulders = Stroke(abs(across)-(.32+.048*sin(along*6.283)),.086) * wall;
                return Etch(spine*.93,shoulders*.84+bed*.33,glow*.52,carbon*.62,cool);
            }

            float4 MusicalMuzzle(float2 p, float age)
            {
                // A finite oscilloscope wave packet rather than a starburst.
                // Its signed oscillations, decay envelope and zero reference
                // are readable as a little recorded sample in first person.
                float axis = p.x;
                float quiet = _ShotWave.z;
                float plate = Gate(axis,-.89,.89) * Gate(p.y,-.75,.75);
                float envelope = (1-smoothstep(.18,.93,abs(axis))) * (.62+.17*quiet);
                envelope *= lerp(1,.58,smoothstep(.08,.92,age));
                float echo = _ShotWave.w;
                float cycle = axis*9.41;
                float signal = sin(cycle)*envelope + echo*.12*sin(cycle*2)*envelope;
                float stroke = Stroke(p.y - signal, .056)*plate;
                float ghost = Stroke(p.y - signal, .124)*plate;
                float index = Stroke(p.y,.018)*Gate(abs(axis),.68,.92);
                float offset = .038+.059*echo;
                float sideTicks = Stroke(abs(axis)-.719,.016)*Gate(abs(p.y),.15,.42+offset);
                float harmonic = Stroke(p.y+signal*.52,.028)*plate*echo*.37;
                float key = Stroke(p.y-signal,.135)*plate*.68;
                float halo = (1-smoothstep(.11,.76,length(p*float2(.75,1.14)))) * .27;
                float fade = 1-smoothstep(.10,.99,age);
                return Etch(stroke*.85,ghost*.53+index*.47+sideTicks*.45+harmonic,halo+ghost*.26,key,fade);
            }

            float4 ContactStamp(float2 p, float age)
            {
                float radius = length(p);
                float expansion = lerp(.23,.66,smoothstep(0,.82,age));
                float quiet = _ShotWave.z;
                float hot = (1-smoothstep(.075,.224,radius)) * (1-smoothstep(.03,.37,age));
                float ring = Stroke(radius-expansion,.054);
                float voids = smoothstep(.10,.24,min(abs(p.x),abs(p.y)));
                float edge = Stroke(radius-expansion,.139) * (.54+voids*.39);
                float rim = ring * (.50+.36*voids);
                float load = lerp(.46,.65,_ShotWave.w);
                float tail = (1-smoothstep(.12,1,age)) * (1-.24*quiet);
                return Etch(hot*.67+rim*load, edge*.68,edge*.30,edge*.58,tail);
            }

            float4 Frag(Varyings input):SV_Target
            {
                float age = saturate(_ShotWave.y);
                if (_ShotWave.x < .5) return RayStamp(input.uv,age);
                float2 p = input.uv * 2 - 1;
                if (_ShotWave.x < 1.5) return MusicalMuzzle(p,age);
                return ContactStamp(p,age);
            }
            ENDHLSL
        }
    }
}
