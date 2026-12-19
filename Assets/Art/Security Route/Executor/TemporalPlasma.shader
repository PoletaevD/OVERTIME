Shader "Overtime/Executor/Temporal Plasma"
{
    Properties
    {
        [HDR] _Tint("Plasma", Color) = (4, .10, .02, 1)
        _Opacity("Opacity", Range(0, 1)) = 1
        _Clock("Encounter Time", Float) = 0
        _Core("Solid Core", Range(0, 1)) = 0
        [HideInInspector] _SurfaceFront("Front Radius and Width", Vector) = (0, 0, 0, 0)
        [HideInInspector] _SurfacePurge("Purge Warning and Blast", Vector) = (0, 0, 0, 0)
        [HideInInspector] _PurgeProjection("Receiver Surface", Vector) = (0,0,0,0)
        [HideInInspector] _SrcBlend("Source Blend", Float) = 1
        [HideInInspector] _DstBlend("Destination Blend", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZTest LEqual
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 chamber : TEXCOORD1; };
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Opacity;
                float _Clock;
                half _Core;
                float4 _SurfaceFront;
                float4 _SurfacePurge;
                float4 _PurgeProjection;
            CBUFFER_END
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.chamber = input.positionOS.xyz;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                if (_SurfacePurge.x > 0.0)
                {
                    float2 cell = abs(frac(uv * .36) - .5);
                    float grid = smoothstep(.435, .482, max(cell.x, cell.y));
                    float reduced = step(3.5, _SurfacePurge.w);
                    float hot = step(.5, _SurfacePurge.w - 4.0 * reduced);
                    float drift = _Clock * (1.0 - reduced) * .33;
                    float diagonal = frac((uv.x + uv.y) * .51 - drift);
                    float warnBars = smoothstep(.56, .65, diagonal) * (1.0 - smoothstep(.78,.88,diagonal));
                    float hatchA = smoothstep(.71,.82, frac((uv.x + uv.y) * .69));
                    float hatchB = smoothstep(.77,.88, frac((uv.x - uv.y) * .69));
                    float crosshatch = max(hatchA, .78 * hatchB);

                    // Read the nearest seam in chamber metres, not in the flat
                    // approximation: trim and bevel keep the seam at their depth.
                    float radiusAtFace = sqrt(max(0.0, dot(input.chamber.xz, input.chamber.xz) - uv.x*uv.x));
                    float edge = min(radiusAtFace * _PurgeProjection.z - abs(uv.x),
                                     min(uv.y, _PurgeProjection.y - uv.y));
                    float border = _PurgeProjection.x * (1.0 - smoothstep(.085,.18,edge));
                    float lines = lerp(max(grid*.55, warnBars*.66), max(grid*.52, crosshatch*.85), hot);
                    lines = max(lines, border);
                    float burst = _SurfacePurge.z * (1.0 - .87*reduced) * (.06 + .17*crosshatch);
                    half3 basePaint = lerp(half3(.22,.09,.025), half3(.23,.024,.018), hot);
                    half3 paint = lerp(basePaint, _Tint.rgb, saturate(lines + burst));
                    float alpha = (.27 + .59*lines + burst) *
                        lerp(.93 + .07*_SurfacePurge.y, 1.0, hot) * _Opacity;
                    return half4(paint, saturate(alpha));
                }
                if (_SurfaceFront.y > 0.0)
                {
                    float radial = (uv.x - _SurfaceFront.x) / _SurfaceFront.y;
                    clip(1.0 - abs(radial));
                    float plasma = 1.0 - smoothstep(.16, 1.0, abs(radial));
                    float filament = 1.0 - smoothstep(.04, .23, abs(radial - .23));
                    float current = .76 + .24 * sin(dot(input.chamber, float3(2.8, 1.3, 2.8)) - _Clock * 8.0);
                    return half4((_Tint.rgb * plasma * current + half3(2.7, 1.1, .6) * filament) * _Opacity, 0);
                }
                float bands = sin((uv.x * 17.0 - _Clock * 3.1) * 6.2831853) * .5 + .5;
                float interference = sin((uv.x * 43.0 + uv.y * 5.0 + _Clock * 2.0) * 6.2831853) * .5 + .5;
                float geometry = smoothstep(.40, .78, bands) * (.5 + interference * .5);
                float edge = .35 + .65 * pow(saturate(1.0 - abs(uv.y * 2.0 - 1.0)), .6);
                float intensity = lerp((.23 + geometry * .77) * edge, .65 + .35 * interference, _Core) * _Opacity;
                return half4(_Tint.rgb * intensity, 0);
            }
            ENDHLSL
        }
    }
}

