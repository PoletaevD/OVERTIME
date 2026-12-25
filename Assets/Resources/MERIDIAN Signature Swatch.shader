Shader "MERIDIAN/Signature Swatch UI"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite",2D)="white" {}
        _CoatProfile("Profile",Float)=0
        _StencilComp("Stencil Comp",Float)=8
        _Stencil("Stencil",Float)=0
        _StencilOp("Stencil Op",Float)=0
        _StencilWriteMask("Write Mask",Float)=255
        _StencilReadMask("Read Mask",Float)=255
        _ColorMask("Color Mask",Float)=15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Use Alpha Clip",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
        ZWrite Off Cull Off Lighting Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "MeridianSignatureInk.hlsl"
            struct vin {float4 p:POSITION;float2 uv:TEXCOORD0;fixed4 c:COLOR;};
            struct vout {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;float4 p:TEXCOORD1;fixed4 c:COLOR;};
            float _CoatProfile;float4 _ClipRect;
            vout vert(vin i){vout o;o.clip=UnityObjectToClipPos(i.p);o.p=i.p;o.uv=i.uv;o.c=i.c;return o;}
            fixed4 frag(vout i):SV_Target
            {
                float a,b;float3 lo,hi;
                // Static swatch; hover, elapsed time or reduced motion cannot suggest a shot occurred.
                SignatureInk(_CoatProfile,i.uv.x,i.uv.y,0,.8,0,0,a,b,lo,hi);
                float3 rgb=lerp(lo*.20,lerp(lo,hi,saturate(b)),max(a,b));
                fixed4 c=fixed4(rgb*i.c.rgb,.96*i.c.a);
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.p.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
