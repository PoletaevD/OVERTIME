Shader "MERIDIAN/Affix Flux"
{
    SubShader
    {
        Tags { "Queue" = "Transparent+8" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Continuous Affix Volume"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 pigment : COLOR;
                float2 uv : TEXCOORD0;
                float4 form : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 pigment : COLOR;
                float2 uv : TEXCOORD0;
                float3 form : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.pigment = v.pigment;
                o.uv = v.uv;
                o.form = v.form.xyz;
                return o;
            }

            float Speck(float2 p)
            {
                p = frac(p * float2(.1031,.11369));
                p += dot(p,p.yx+19.19);
                return frac((p.x+p.y)*p.x);
            }

            float Grain(float2 p)
            {
                float2 cell=floor(p);
                float2 d=frac(p);
                d=d*d*(3.0-2.0*d);
                return lerp(lerp(Speck(cell),Speck(cell+float2(1,0)),d.x),
                    lerp(Speck(cell+float2(0,1)),Speck(cell+1.0),d.x),d.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half2 side = i.uv * 2.0h - 1.0h;
                float tide = i.form.y;
                float seed = i.form.z;
                half field;
                half hot;
                if(i.form.x < .5)
                {
                    half across = abs(side.x + .12h * (Grain(float2(i.uv.y * 6.1, tide * 1.23)) - .5));
                    half taper = .56h + .44h * smoothstep(0.0h, .30h, min(i.uv.y, 1.0h - i.uv.y));
                    hot = 1.0h - smoothstep(.02h, .54h, across);
                    field = (1.0h - smoothstep(.08h, 1.0h, across)) * taper;
                    field *= .50h + .50h * Grain(float2(i.uv.y * 8.3, tide * 2.6));
                }
                else if(i.form.x < 1.5)
                {
                    float g = Grain(side*float2(3.2,3.8)+float2(tide*.44,seed*6.13-tide*.71));
                    float shape = Grain(side*float2(7.7,7.1)+float2(-tide*.25,seed*10.31+tide*.35));
                    float oval = length(side * float2(1.0,.90) + .16 * (g - .5));
                    half rim = 1.0h - smoothstep(.12h,.995h,oval + (g - .53) * .28);
                    field = rim * rim * (.23h + .54h * g + .29h * shape);
                    hot = rim * rim * (.18h + g * .23h);
                }
                else if(i.form.x < 2.5)
                {
                    half chisel = abs(side.x + side.y*lerp(-.34,.42,seed))*(1.16h + abs(side.y)*.45h) +
                        abs(side.y)*.86h;
                    field = 1.0h-smoothstep(.70h,.99h,chisel);
                    half fracture = abs(side.x-side.y*lerp(.24,-.56,seed));
                    hot = (1.0h-smoothstep(.06h,.40h,fracture)) * field;
                    field *= .64h + .36h * Grain(side*float2(3.7,5.9)+seed*14.1);
                }
                else if(i.form.x < 3.5)
                {
                    half radius = length(side);
                    hot = 1.0h - smoothstep(.04h,.34h,radius);
                    field = 1.0h - smoothstep(.06h,.98h,radius);
                    field *= field;
                }
                else
                {
                    float ripple = Grain(side * 5.1 + float2(tide*.21,seed*4.8));
                    half shell = abs(length(side + float2(.07,-.04)) - .67h + (ripple - .5) * .31);
                    field = (1.0h - smoothstep(.025h,.33h,shell)) * (.19h + .62h*ripple);
                    hot = field * .57h;
                }

                half alpha = field * i.pigment.a;
                half3 tint = i.pigment.rgb;
                half3 radiance = tint * (.68h + hot*2.08h) + sqrt(tint) * hot * .28h;
                return half4(radiance * alpha, alpha * lerp(.35h,.60h,hot));
            }
            ENDHLSL
        }
    }
}
