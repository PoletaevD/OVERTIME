Shader "Overtime/DeadAir/Arena38 Stage Optics"
{
    Properties { [HideInInspector] _StagePortrait ("Portrait center (world) and radius", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue"="Transparent+16" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Arena38Optics"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZTest LEqual
            ZWrite Off
            Cull Off
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StageVertex
            #pragma fragment StageFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _StagePortrait;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tint : COLOR;
                float4 shape : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float4 shape : TEXCOORD2;
                float3 toAxis : TEXCOORD3;
                half3 tint : COLOR;
            };

            Varyings StageVertex(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.shape = input.shape;
                // The radial offset collapses every ring onto its true optical axis.
                // Keep projection unclamped until interpolation, including across the poles.
                float3 eye = GetCameraPositionWS();
                float3 sight = _StagePortrait.xyz - eye;
                output.toAxis = output.world - eye - output.normal * input.shape.y;
                output.shape.w = dot(output.toAxis, sight) / max(dot(sight, sight), .0001);
                output.tint = input.tint.rgb;
                return output;
            }

            half4 StageFragment(Varyings input) : SV_Target
            {
                float3 toEye = GetCameraPositionWS() - input.world;
                float nearFade = smoothstep(.40, 2.40, length(toEye));
                float amount;
                if (abs(input.shape.z - 1.0) < .24)
                {
                    // Saved beam side normals yield a feathered path-length approximation; no
                    // screen-space feedback, repeated point lights, noise flicker, or depth reads.
                    float side = abs(dot(normalize(input.normal), SafeNormalize(toEye)));
                    float path = smoothstep(.04, .18, input.shape.x) *
                        (1.0 - smoothstep(.65, 1.0, input.shape.x));
                    amount = path * pow(saturate(side), 1.40) * nearFade * .86;

                    // Only soften the stretch of haze intersecting the finite sightline.
                    // Give the whole cross-section the same gain, not a cut-out around the CRT.
                    if (_StagePortrait.w > 0.0)
                    {
                        float along = saturate(input.shape.w);
                        float3 offset = input.toAxis - along * (_StagePortrait.xyz - GetCameraPositionWS());
                        float clearance = length(offset) - input.shape.y - along * _StagePortrait.w;
                        amount *= lerp(.035, 1.0, smoothstep(0.0, 2.8, clearance));
                    }
                }
                else
                {
                    float roundDist = length(input.shape.xy);
                    float tileDist = max(abs(input.shape.x), abs(input.shape.y));
                    float footprint = input.shape.z < .25 ? lerp(tileDist,roundDist,.29) : roundDist;
                    float feather = 1.0 - smoothstep(.10,.99,footprint);
                    amount = feather * (0.50 + .50*feather) * nearFade;
                }
                return half4(input.tint * amount, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
