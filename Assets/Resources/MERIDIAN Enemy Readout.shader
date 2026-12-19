Shader "MERIDIAN/Enemy Readout"
{
    Properties
    {
        [PerRendererData] _Mode ("Mode", Float) = 0
        [PerRendererData] _Readout ("Health, tail, shield, opacity", Vector) = (1,1,0,1)
        [PerRendererData] _Signal ("Impact, block, time, motion", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Contact"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Readout;
                float4 _Signal;
                float _Mode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            float Width(float at, float width)
            {
                return 1.0 - smoothstep(width, width + max(0.0007, fwidth(at)), abs(at));
            }

            float Band(float x, float lo, float hi)
            {
                return smoothstep(lo - fwidth(x), lo, x) * (1.0 - smoothstep(hi, hi + fwidth(x), x));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float hit = saturate(_Signal.x);
                half3 cyan = half3(.12h, 1.10h, 2.45h);
                if (_Mode > .5)
                {
                    float rim = pow(1.0 - saturate(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS))), 2.5);
                    float latitude = max(Width(i.uv.y - .23, .008), Width(i.uv.y - .68, .01));
                    float bar = Width(frac(i.uv.x * 9.0) - .5, .033);
                    float trace = Width(frac(i.uv.y - _Signal.z * .37 * _Signal.w) - .5, .013) * _Signal.w;
                    float grain = saturate(latitude + .36 * bar + .54 * trace);
                    float alive = step(.001, _Readout.z);
                    float ink = (.024 + rim * .29 + grain * (.055 + rim * .46)) * alive;
                    float ring = (.035 + rim * .51 + grain * .23) * hit * _Signal.y;
                    return half4(lerp(cyan, half3(.77h, 1.65h, 2.7h), hit * _Signal.y),
                        saturate(ink * (.63 + .37 * sqrt(saturate(_Readout.z))) + ring));
                }

                float2 p = i.uv - .5;
                float bevel = abs(p.x) + abs(p.y) * .064;
                float cut = 1.0 - smoothstep(.49, .49 + fwidth(bevel), bevel);
                float body = Band(i.uv.y, .26, .81);
                float rail = max(Width(i.uv.y - .89, .038), Width(i.uv.y - .13, .037));
                float row = Band(i.uv.y, .35, .73);
                float x = saturate((i.uv.x - .035) / .93);
                float fill = 1.0 - smoothstep(_Readout.x, _Readout.x + max(.001, fwidth(x)), x);
                float tail = (1.0 - smoothstep(_Readout.y, _Readout.y + .02, x)) * (1.0 - fill);
                float cells = 1.0 - Width(frac(x * 8.0) - .5, .025);
                float charge = Band(i.uv.y, .14, .23) * step(.001, _Readout.z) *
                    (1.0 - smoothstep(_Readout.z, _Readout.z + .012, x));
                half3 amber = lerp(half3(1.75h,.16h,.065h), half3(2.15h,.89h,.17h), smoothstep(.19,.62,_Readout.x));
                half3 ink = half3(.014h,.022h,.029h);
                ink += half3(.21h,.30h,.37h) * rail;
                ink += amber * (fill * .97h + tail * .24h) * row * cells;
                ink += cyan * charge;
                ink += half3(.54h,.75h,1.05h) * hit * (.32 * rail + charge * _Signal.y);
                float alpha = cut * _Readout.w * saturate(.80 * body + .73 * rail + charge + .2 * row);
                return half4(ink, alpha);
            }
            ENDHLSL
        }
    }
}
