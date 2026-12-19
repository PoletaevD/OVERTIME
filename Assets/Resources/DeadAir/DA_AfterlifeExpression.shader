Shader "Overtime/DeadAir/Afterlife Expression"
{
    Properties
    {
        [MainTexture] _BaseMap ("Bent glass calibration", 2D) = "white" {}
        [HideInInspector] _NightInk ("Club filament and use flag", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Pass
        {
            Name "AfterlifeGlass"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GlassVertex
            #pragma fragment GlassFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _ToBowl;
                float4x4 _FromBowl;
                float4 _Expression;
                float4 _NightInk;
            CBUFFER_END

            struct Attributes { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };

            // Engineer's anamorphic drawing plane, not the live player's camera.
            // Map the actual bent filaments back onto the design drawing, articulate just
            // eyes, brows and teeth, then put them back at their original shell depths.
            float3 Bend(float3 p, float row)
            {
                if (row < 2.5) return p;
                const float3 origin = float3(0, -17.558, -.6);
                const float3 forward = float3(0, .36325123, .93169123);
                const float3 up = float3(0, .93169123, -.36325123);
                float r = length(p);
                float3 d = p * (19.0 / r) - origin;
                float2 q = 39.8 * float2(d.x, dot(d,up)) / max(.1, dot(d,forward));
                float a = abs(q.x);
                float handed = sign(q.x);
                float side = saturate((a-1.0)*.242);
                bool eyes = (row >= 4.0 && a < 5.62 && q.y > -2.40 && q.y < 3.76);
                bool teeth = (a < 2.84 && q.y < -4.18 && q.y > -7.16 && (row == 3.0 || row == 6.0));
                if (eyes)
                {
                    float lift = _Expression.x * handed;
                    float shut = saturate(_Expression.y + max(0.0, -lift) * .38);
                    if (q.y > (1.43 + .37 * (a - 1.0)) && (row == 4.0 || row == 6.0))
                    {
                        q.y += lift * .35 + .26 * (1.0 - shut) + _Expression.w * .18;
                    }
                    else
                    {
                        float bendAxis = .15 + (side-.5) * _Expression.w;
                        q.y = lerp(q.y, bendAxis, shut) + lift * .25;
                    }
                }
                else if (teeth)
                {
                    // The five physical key bars bow upwards at the corners. Never pulse brightness.
                    float sweep = round(a/1.148)*.5;
                    q.y += _Expression.z * sweep * sweep + _Expression.x * handed * sweep * .58;
                    q.x += handed * .22 * sweep * max(0.0, _Expression.z);
                }
                else return p;
                float3 ray = normalize(forward*39.8 + up*q.y + float3(q.x,0,0));
                float b = dot(origin,ray);
                float t = -b + sqrt(b*b + 361.0 - dot(origin,origin));
                return normalize(origin + t*ray)*r;
            }

            Varyings GlassVertex(Attributes v)
            {
                Varyings o;
                float3 bowl = mul(_ToBowl, float4(v.p,1)).xyz;
                float3 pose = Bend(bowl, floor(v.uv.y * 16.0));
                o.p = TransformObjectToHClip(mul(_FromBowl,float4(pose,1)).xyz);
                o.uv = v.uv;
                return o;
            }
            half4 GlassFragment(Varyings v) : SV_Target
            {
                float3 source = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, v.uv).rgb;
                float row = fmod(floor(16.0*v.uv.y),8.0);
                float y = dot(source,float3(.26,.59,.15));
                float filamentMask = step(2.5,row)*step(row,5.5);
                float3 dark = source * float3(.28,.29,.45);
                float3 phosphor = _NightInk.rgb * min(.76, (.14 + pow(saturate(y),.76)*.92)) +
                    dark*.08;
                return half4(lerp(source,lerp(dark,phosphor,filamentMask),saturate(_NightInk.w)),1);
            }
            ENDHLSL
        }
    }
}
