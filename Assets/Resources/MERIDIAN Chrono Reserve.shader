Shader "Overtime/UI/Chrono Reserve"
{
    Properties
    {
        [PerRendererData] _MainTex ("Graphic", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Rise ("Arc rise", Float) = 8
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Chrono Reserve"

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Fragment
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float4 arc : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float4 arc : TEXCOORD0;
                float2 clipPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float _Rise;
            float4 _Color;
            float4 _ClipRect;

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.arc = v.arc;
                o.clipPosition = v.vertex.xy;
                return o;
            }

            // Distance to a circular arc segment, not to the underlying unlimited
            // circle. Clamping to the authored end gives a genuine rounded cap.
            float SegmentDistance(float2 p, float radius, float angle, float first, float last)
            {
                float nearest = clamp(angle, first, last);
                float s, c;
                sincos(nearest, s, c);
                return length(p - float2(s, c) * radius);
            }

            float Coverage(float distanceFromEdge)
            {
                float feather = max(.001, .56 * fwidth(distanceFromEdge));
                return 1 - smoothstep(-feather, feather, distanceFromEdge);
            }

            half3 LinearInk(half3 value)
            {
                #if !defined(UNITY_COLORSPACE_GAMMA)
                return GammaToLinearSpace(value);
                #else
                return value;
                #endif
            }

            half4 Fragment(Varyings i) : SV_Target
            {
                float rise = max(.01, _Rise);
                float span = max(1, i.arc.w);
                float ratio = saturate(i.arc.z);
                float radius = (span * span + rise * rise) / (2 * rise);
                float2 samplePos = i.arc.xy + float2(0, radius - rise);
                float angle = atan2(samplePos.x, samplePos.y);
                float edge = atan2(span, radius - rise);
                float end = lerp(-edge, edge, ratio);
                float track = Coverage(SegmentDistance(samplePos, radius, angle, -edge, edge) - 2.84) * .40;
                float fill = Coverage(SegmentDistance(samplePos, radius, angle, -edge, end) - 4.0) *
                    smoothstep(0, .009, ratio);

                float q = saturate((angle + edge) / max(.0001, end + edge));
                float palette = 1 - smoothstep(.15, .52, ratio);
                half3 tail = lerp(half3(78, 186, 233) / 255, half3(224, 88, 85) / 255, palette);
                half3 head = lerp(half3(154, 244, 222) / 255, half3(255, 202, 137) / 255, palette);
                half3 live = LinearInk(lerp(tail, head, q * q * (3 - 2 * q)));
                half3 muted = LinearInk(half3(108, 157, 167) / 255);

                track *= 1 - fill;
                float opacity = i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                opacity *= UnityGet2DClipping(i.clipPosition, _ClipRect);
                #endif
                half alpha = (fill + track) * opacity;
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - .001);
                #endif

                return half4((live * fill + muted * track) * i.color.rgb * opacity, alpha);
            }
            ENDCG
        }
    }
}
