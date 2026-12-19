Shader "MERIDIAN/Courier"
{
    Properties
    {
        _Tint ("Signal", Vector) = (.4,.87,.97,1)
        _FlightAccent ("Payload ink", Vector) = (1,1,1,0)
        _FlightStyle ("Mark, ally, quiet, direction", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            // Facets are tiny; a fixed broad upper key keeps their contours readable
            // in the shadow of a gallery. No scene lights, clocks or motion vectors.
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _FlightAccent;
                float4 _FlightStyle;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 paint : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normal : NORMAL, half4 mask : COLOR)
            {
                Varyings v;
                // Bound the near-field silhouettes, even through the long glass.
                // Keep their centre, hue, facets and recorded rotation, with no fade or timer.
                bool disc = abs(_FlightStyle.x - 5.0) < .25;
                bool cage = abs(_FlightStyle.x - 3.0) < .25;
                bool clockPair = abs(_FlightStyle.x - 6.0) < .25;
                bool rail = abs(_FlightStyle.x - 10.0) < .25;
                if (disc || cage || clockPair || rail)
                {
                    float depth = TransformObjectToHClip(float3(0,0,0)).w;
                    float unit = length(TransformObjectToWorldDir(float3(1,0,0), false));
                    // Lens 6 shares one seal between the pulse and its queued echo.
                    // Measure the ring at rest, not at its current scale: the recorded
                    // contraction must remain visible as the echo is about to leave.
                    // Pair each silhouette radius with its maximum fraction of screen height.
                    // The long filament needs room for its end rings through the narrow optic.
                    float2 field = disc ? float2(.29, .139) : float2(.18, .096);
                    if (rail) field = float2(.111, .088);
                    field.x *= unit;
                    if (clockPair) field = float2(.26, .138);
                    float projection = field.x * abs(GetViewToHClipMatrix()._m11);
                    positionOS *= saturate(depth * field.y / max(.0001, projection));
                }
                v.position = TransformObjectToHClip(positionOS);
                float3 n = TransformObjectToWorldNormal(normal);
                float3 eye = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(positionOS));
                half key = saturate(dot(n, float3(-.43,.81,-.4)) * .45h + .55h);
                half rim = pow(saturate(1.0h - abs(dot(n,eye))), 2.0h);
                half3 dye = lerp(_Tint.rgb, half3(.43,.67,1), saturate(-_FlightStyle.w) * .34h);
                half3 element = lerp(dye, _FlightAccent.rgb, step(.5,_FlightAccent.w) * .84h);
                half3 cold = half3(.027,.039,.045) * (.49h + key) + rim * .29h * dye;
                half3 ceramic = half3(.89,.84,.73) * (.35h+.61h*key) + rim * element * .27h;
                half3 power = element * (1.14h+key*.52h);
                half3 filament = lerp(dye,half3(1,.97,.87),.63h)*2.21h;
                half3 emission = mask.r < .85h ? power : filament;
                v.paint = mask.r < .17h ? cold : mask.r < .5h ? ceramic : emission * _Tint.w * lerp(1,.54h,_FlightStyle.z);
                return v;
            }

            half4 Frag(Varyings input) : SV_Target { return half4(input.paint,1); }
            ENDHLSL
        }
    }
}
