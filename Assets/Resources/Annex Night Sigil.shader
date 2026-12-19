Shader "OVERTIME/Annex Night Sigil"
{
    Properties
    {
        _Ink ("Trace intensity", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ROOM LINTEL GLASS"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4x4 _ModelToLintel;
                float _Ink;
            CBUFFER_END

            struct Attributes { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.position = TransformObjectToHClip(mul(_ModelToLintel,float4(v.position,1)).xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Same UV film slots as the commissioned AFTERLIFE FBX. Cold lacquer
                // frames 3..5, the headphone, cheek, eye and lettered jaw glass.
                half channel = floor(i.uv.y * 16.0);
                half row = fmod(channel,8.0);
                half etched = step(3.0,row) * (1.0-step(6.0,row));
                half bevel = saturate(i.uv.x * 2.0 - .5);
                half3 dead = lerp(half3(.007,.017,.026),half3(.034,.079,.114),bevel);
                half3 tracing = lerp(half3(.015,.20,.32),half3(.055,.81,1.18),bevel);
                tracing *= channel < 8.0 ? 1.0 : .69;
                half3 ink = lerp(dead,tracing,etched);
                // No HDR is required; the cyan edge remains visible with bloom disabled.
                #if defined(UNITY_COLORSPACE_GAMMA)
                    ink = LinearToSRGB(ink);
                #endif
                return half4(ink, _Ink * lerp(.19, .84, etched));
            }
            ENDHLSL
        }
    }
}
