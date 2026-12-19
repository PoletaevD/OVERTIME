Shader "MERIDIAN/Compression Front"
{
    Properties
    {
        [HideInInspector] _Phase ("World age, radius, quiet, seed", Vector) = (0,5.25,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+4" }
        Pass
        {
            Name "Restructuring"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Phase;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 p : TEXCOORD0;
                float nearFade : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings output;
                float3 eye = TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                output.p = position.xy * 2.0;
                float width = _Phase.y * lerp(.89, .51, _Phase.z);
                // Keep a close detonation local to the hit, never a full-screen flash.
                width = min(width, max(.05, -eye.z * .59));
                eye.xy += output.p * width;
                output.position = mul(UNITY_MATRIX_P, float4(eye,1));
                output.nearFade = smoothstep(.18,1.34,-eye.z);
                return output;
            }

            float pulse(float distance, float width, float feather)
            {
                return 1.0 - smoothstep(max(0.0,width-feather), width+feather, abs(distance));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.p;
                float r = length(p);
                float age = _Phase.x, quiet = _Phase.z;
                float t = lerp(age,.32 + age * .28,quiet);
                float a = atan2(p.y,p.x + 0.00001) + 6.283185 * _Phase.w;
                float aa = max(.0018,min(.07,fwidth(r)));
                float front = 1.0 - pow(saturate(1.0 - t),4.0);
                float tail = 1.0 - smoothstep(.22,1,age);
                // Ink rosettes peeling back from a white, almost square time stamp.
                float curls = .041*sin(7*a-4*t) + .032*sin(13*a+5*t) + .013*sin(23*a + 3*t);
                float rim = .13 + (.24 + curls)*front;
                float soot = 1-smoothstep(rim-.095,rim+.09,r);
                float lobes = pulse(r - rim + .085,.065,.060) * (.5+.5*sin(7*a + 9*t));
                float core = 1-smoothstep(.03,.24 + curls*.42,r + t*.29);
                float heat = 1-smoothstep(.06,.42,r + t*.23 - curls*.7);
                float d = max(abs(p.x),abs(p.y));
                float seal = pulse(d - .28 * front,.009,aa) * (1-smoothstep(.02,.31,t));
                // Split chronometer dials, arch and index cuts at different speeds.
                float gate = smoothstep(.06,.27,abs(sin(5*a + 2.1*t)));
                float annulus = pulse(r - .66*front,.012,aa+.006) * gate * (1-smoothstep(.19,.62,t));
                float indexMark = pulse(r - .53*front,.034,aa) * pulse(frac(a*3.819718+.5)-.5,.083,.05);
                indexMark *= 1-smoothstep(.27,.65,t);
                // Radial flecks each get a different delay, speed, and length; no frame-time noise.
                float sector = a * 5.729578;
                float random = frac(sin(floor(sector)*53.79+7.82)*348.14);
                float along = .18 + (.49+.30*random)*front;
                float spark = pulse((frac(sector)-.5)*r,.018,.012) * pulse(r-along,.035+.13*(1-t)*random,.025+aa);
                spark *= smoothstep(.07,.22,t) * (1-quiet);
                float flare = pulse(p.y,.006,aa+.008)*(1-smoothstep(.12,.79,abs(p.x)))*(1-smoothstep(.04,.31,t));
                float light = core + seal + annulus + flare + spark + .68*indexMark;
                float fade = input.nearFade * tail * (1-.52*quiet);
                float3 glow = float3(1,.31,.043)*(heat*1.36 + lobes*.69 + annulus*.89 + spark) +
                    float3(1,.8,.42)*light*1.72 + float3(1,.98,.89)*core;
                float density = saturate(soot*.68 + heat*.38 + light);
                return half4(glow*fade, density*fade);
            }
            ENDHLSL
        }
    }
}
