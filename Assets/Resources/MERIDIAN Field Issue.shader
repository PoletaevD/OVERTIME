Shader "MERIDIAN/Field Issue"
{
    Properties
    {
        [HideInInspector] _Energy ("Element", Color) = (1, 0.53, 0.2, 1)
        [HideInInspector] _Drive ("Flash, charge, time, motion", Vector) = (0,0,0,0)
        [HideInInspector] _SrcBlend ("Source", Float) = 1
        [HideInInspector] _DstBlend ("Destination", Float) = 0
        [HideInInspector] _DepthWrite ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Issue"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_DepthWrite]
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Energy;
                float4 _Drive;
                float _SrcBlend, _DstBlend, _DepthWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 paint : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 pigment : TEXCOORD2;
                half4 finish : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                half code = floor(v.paint.a * 255.0h + 0.5h);
                half spark = 1.0h - step(0.5h, abs(code - 16.0h));
                half element = 1.0h - step(0.5h, abs(code - 13.0h));
                half film = 1.0h - step(1.0h, abs(code - 14.5h));
                half powered = step(8.5h, code) * (1.0h - step(17.5h, code));
                half metal = 1.0h - step(1.0h, abs(code - 3.5h));
                float3 fieldVertex = v.positionOS.xyz;
                // The two fork filaments are the only animated vertices. Preserve all contours in reduced motion.
                float wave = fieldVertex.z * 68.0 + _Drive.z * 18.0;
                fieldVertex.xy += spark * _Drive.w * (0.0045 + 0.003 * _Drive.x) * float2(cos(wave), sin(1.7 * wave));
                o.positionWS = TransformObjectToWorld(fieldVertex);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                half band = 0.5h + 0.5h * sin(fieldVertex.z * 25.0 + fieldVertex.y * 6.0 - _Drive.z * 3.2);
                half3 tint = lerp(v.paint.rgb, _Energy.rgb, element);
                o.pigment = half4(tint, film);
                o.finish = half4(powered, metal, band, spark);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 eye = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 baseTone = i.pigment.rgb;
                half fresnel = 1.0h - saturate(dot(n, eye));
                half edge = fresnel * fresnel;
                half glass = i.pigment.a;
                half metal = i.finish.y;
                Light key = GetMainLight();
                half3 studio = normalize(half3(-0.54h, 0.81h, 0.35h));
                half broad = saturate(dot(n, studio) * 0.58h + 0.42h);
                half direct = saturate(dot(n, key.direction) * 0.65h + 0.35h);
                half3 bounce = max(SampleSH(n), half3(0.20h, 0.22h, 0.24h));
                half3 light = min(0.27h + broad * 0.47h + bounce * 0.24h +
                    key.color * direct * 0.36h, half3(1.15h, 1.15h, 1.14h));
                half3 reflected = reflect(-eye, n);
                half glint = pow(saturate(dot(reflected, studio)), 14.0h + metal * 20.0h);
                half strip = smoothstep(0.76h, 0.98h, reflected.y);
                half3 rim = half3(0.74h, 0.88h, 1.0h) * (0.05h + metal * 0.13h);
                half3 surface = baseTone * light + (edge + strip * 0.34h) * rim +
                    glint * (0.12h + 0.35h * metal);
                half power = 1.50h + 0.80h * _Drive.x + 0.63h * _Drive.y +
                    _Drive.w * i.finish.z * 0.22h + i.finish.w;
                half3 lit = lerp(surface, baseTone * power, i.finish.x);
                half alpha = lerp(1.0h, 0.064h + edge * 0.22h, glass);
                return half4(MixFog(lit, i.fogFactor), alpha);
            }
            ENDHLSL
        }
    }
}
