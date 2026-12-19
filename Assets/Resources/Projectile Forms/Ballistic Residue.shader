Shader "MERIDIAN/Ballistic Residue"
{
    Properties { [HideInInspector] _Cast ("Layer", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+1" }
        Pass
        {
            Name "Material Memory"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Cast;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 data : TEXCOORD1;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 data : TEXCOORD1;
                float4 color : COLOR;
            };

            Varyings Vert(Attributes v)
            {
                Varyings output;
                output.position = TransformObjectToHClip(v.position.xyz);
                output.uv = v.uv;
                output.color = v.color;
                output.data = v.data;
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 4324.479);
            }

            float Grain(float2 p)
            {
                float2 i = floor(p);
                float2 u = frac(p);
                u = u*u*(3.0-2.0*u);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),u.x),
                    lerp(Hash(i+float2(0,1)),Hash(i+1),u.x),u.y);
            }

            float Line(float d, float width, float feather)
            {
                return 1-smoothstep(max(0,width-feather), width+feather, abs(d));
            }

            half4 Stain(Varyings input)
            {
                float2 p = input.uv * 2 - 1;
                float seed = input.color.g;
                float type = input.color.r;
                float slash = input.color.b;
                float2 q = p * lerp(float2(1,1), float2(.81,1.66), slash);
                float r = length(q);
                float jitter = Grain(q * 7.6 + seed * 31.7);
                float crags = Grain(q * 21.3 - seed * 51.4);
                float rough = r + .19 * (jitter - .5) + .075 * (crags-.5);
                float soften = max(.024, fwidth(r)*.72);
                float angle = atan2(q.y,q.x);
                float core = 1 - smoothstep(.275-soften, .375+soften, rough);
                float shoulder = Line(rough-.371,.112,soften);
                float split = cos(angle * lerp(6,10,seed) + .79*sin(11*r+seed*3) + .6*jitter);
                float cracks = smoothstep(.943-soften*.35,.99,split) * smoothstep(.25,.36,r)
                    * (1-smoothstep(.55,.92,r)) * (.55+.45*jitter);
                float fragments = smoothstep(.61,.86,crags)*(1-smoothstep(.32,.89,r))*(.32+.46*jitter);
                float shell = 1-smoothstep(.47,.98,rough);
                half3 coal = half3(.073,.055,.046) + half3(.14,.105,.065) * crags;
                // Bright aggregate lips on charcoal; carbon and copper against ivory walls.
                half3 edge = lerp(half3(.33,.29,.23),half3(.78,.69,.52),jitter);
                half3 pigment = (coal*(core*.86+shell*.13) + edge * (shoulder*.53 + cracks*.23 + fragments*.23));
                float a = saturate(core*.86 + shell*.21 + shoulder*.60 + cracks*.56 + fragments*.26);
                if (type > 1.5 && type < 2.5)
                {
                    float scrape = Line(q.y+.13*(jitter-.5), .139, soften) * (1-smoothstep(.42,.91,abs(q.x)));
                    float lip = Line(abs(q.y)-.190-.05*(crags-.5),.041,soften) * (1-smoothstep(.32,.94,abs(q.x)));
                    pigment = half3(.054,.048,.041)*scrape + half3(.72,.60,.36)*lip * (.34+.64*jitter);
                    a = saturate(scrape*.83 + lip*.62);
                }
                else if (type > 2.5 && type < 3.5)
                {
                    float fracture = cracks * .62 + Line(rough - .38, .046, soften) * .44;
                    pigment = half3(.50,.75,.80) * fracture + coal * core * .31;
                    a = saturate(fracture*.94+core*.39);
                }
                else if (type > 3.5)
                {
                    pigment *= .61;
                    a *= .67;
                }

                float heat = pow(1-saturate(input.data.x), 4.4) * max(shoulder,cracks) * (.44+.4*crags) *
                    (type > 1.5 && type < 2.5 ? 1 : .25);
                pigment += half3(2.06, .69, .16) * heat;
                float fade = input.color.a * (1-smoothstep(.87,1.01,length(p)));
                return half4(pigment * fade, a * fade);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Cast < .5) return Stain(input);
                if (_Cast < 1.5)
                {
                    half mineral = .73h + .42h * Grain(input.uv * 21 + input.data.x * 23);
                    return half4(input.color.rgb * mineral * input.color.a, input.color.a);
                }

                float2 p = input.uv * 2 - 1;
                float r = length(p);
                float seed = input.data.x;
                if (input.data.y > .5)
                {
                    float capsule = 1 - smoothstep(.18,.95,length(float2(p.x*1.72,p.y)));
                    float ember = 1 - smoothstep(.07,.59,length(float2(p.x*2.35,p.y)));
                    float a = capsule * input.color.a;
                    return half4((input.color.rgb * (capsule*.59 + ember*2.09)) * input.color.a,a);
                }
                float grit = Grain(p*4.2 + seed*12.6);
                float fib = Grain(p*10.4 - seed*20.8);
                float plume = pow(saturate(1-smoothstep(.12,.98,r+.19*(grit-.5))),1.44) * (.51+.45*fib);
                float alpha = min(.67,plume*input.color.a);
                half3 dust = lerp(input.color.rgb * .71, input.color.rgb * 1.24, grit);
                return half4(dust * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
