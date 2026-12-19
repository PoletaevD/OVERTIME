Shader "MERIDIAN/Contact Print"
{
    Properties
    {
        [HideInInspector] _HitInk ("Contact ink", Color) = (.62,.75,.80,1)
        [HideInInspector] _HitAccent ("Secondary ink, payload", Vector) = (1,1,1,0)
        [HideInInspector] _HitSignal ("Kind, elapsed, family, quiet", Vector) = (0,0,1,0)
        [HideInInspector] _Substrate ("Contact material", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+6" }
        Pass
        {
            Name "Inscribed pulse"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HitInk;
                half4 _HitAccent;
                float4 _HitSignal;
                float _Substrate;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                return o;
            }

            float Mark(float d, float centre, float width, float feather)
            {
                return 1.0-smoothstep(max(0.0,width-feather), width+feather, abs(d-centre));
            }

            float Capsule(float2 p, float2 a, float2 b, float w, float feather)
            {
                float2 ba=b-a;
                float t=saturate(dot(p-a,ba) / max(.0001,dot(ba,ba)));
                return Mark(length(p-(a+ba*t)),0.0,w,feather);
            }

            float BandGold(float r, float y, float aa)
            {
                return Mark(r,.30,.043,aa)*smoothstep(.16,.28,y)*.86;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float2 a = abs(p);
                float r = length(p);
                float angular = max(a.x * .866 + a.y * .50, a.y);
                float chevron = abs(p.y + a.x*.59 - .54);
                float age = _HitSignal.y;
                float kind = _HitSignal.x;
                float family = _HitSignal.z;
                float quiet = _HitSignal.w;
                float feather = max(.012, min(.12, fwidth(r)*.70));
                float stay = 1.0 - smoothstep(.72, .98, r);
                float pearl = 1.0 - smoothstep(.02,.24,r);
                float ink = 0.0;
                float second = 0.0;

                if (kind < .5)
                {
                    // Material reads before the family. Incised alloy, brittle optical
                    // laminate, chalk spall and matte grip never imply damage dealt.
                    if (_Substrate > 1.5 && _Substrate < 2.5)
                    {
                        ink = Capsule(p,float2(-.17,-.66),float2(.21,.56),.042,feather);
                        second = Capsule(p,float2(.045,-.38),float2(.36,.44),.030,feather)*.66;
                        pearl *= .56;
                    }
                    else if (_Substrate > 2.5 && _Substrate < 3.5)
                    {
                        ink = Capsule(float2(a.x,p.y),float2(.12,-.19),float2(.49,.54),.039,feather);
                        second = Capsule(p,float2(.10,-.04),float2(-.49,-.40),.043,feather)
                               + Capsule(p,float2(.02,.07),float2(.42,.17),.034,feather)*.7;
                        pearl *= .30;
                    }
                    else if (_Substrate > 3.5)
                    {
                        ink = Mark(length(p*float2(.78,1.18)),.33,.045,feather)*.50;
                        second = Mark(angular,.49,.038,feather)*smoothstep(.17,.35,a.y)*.50;
                        pearl *= .18;
                    }
                    else
                    {
                        ink = Capsule(p,float2(-.26,-.33),float2(.16,.33),.053,feather);
                        second = Capsule(p,float2(-.43,.04),float2(-.28,.32),.036,feather)*.80
                               + Capsule(p,float2(.29,-.32),float2(.43,-.1),.029,feather)*.56;
                        pearl *= .35;
                    }
                }
                else if (kind < 1.5)
                {
                    ink = Mark(angular,.40,.070,feather)*(1.0-smoothstep(.20,.39,abs(p.x*p.y)*2.8));
                    second = Capsule(float2(a.x,p.y),float2(.26,-.28),float2(.47,.02),.043,feather)*.81;
                    pearl *= .65;
                }
                else if (kind < 2.5)
                {
                    // A gold register opens at the outside, not a flash over the weakpoint itself.
                    ink = Mark(angular,.58,.066,feather)*smoothstep(.19,.43,max(a.x,a.y*.77));
                    second = Capsule(float2(a.x,a.y),float2(.18,.31),float2(.42,.67),.038,feather)
                           + BandGold(r,a.y,feather);
                    pearl *= .43;
                }
                else if (kind < 3.5)
                {
                    float bevel = max(a.x*1.04, a.y + a.x*.27);
                    ink = Mark(bevel,.61,.087,feather)*smoothstep(.20,.38,a.y);
                    second = Mark(angular,.76,.045,feather)*(1.0-smoothstep(.31,.60,a.x))
                           + Mark(a.y+a.x*.53,.43,.037,feather)*smoothstep(.26,.55,a.x)*.69;
                    pearl *= .12;
                }
                else if (kind < 4.5)
                {
                    ink = Mark(chevron,0,.052,feather)*(1.0-smoothstep(.35,.76,a.x));
                    second = Capsule(p,float2(0,-.54),float2(0,.27),.039,feather);
                    pearl *= .28;
                }
                else if (kind < 5.5)
                {
                    float phase = atan2(p.y,p.x);
                    float bands = smoothstep(.05,.70, abs(cos(phase*3.0+.24)));
                    float expansion = age*(1.0-quiet);
                    ink = Mark(angular,lerp(.49,.81,expansion),.085,feather)*bands;
                    second = Mark(r,.37+expansion*.24,.055,feather)*(1.0-a.y*.51);
                    pearl *= (1.0-age)*.55;
                }
                else if (kind < 6.5)
                {
                    ink = Capsule(p,float2(-.57,-.46),float2(.35,.48),.068,feather);
                    second = Capsule(p,float2(-.30,-.58),float2(.46,.19),.041,feather)*.67;
                    pearl *= .19;
                }
                else if (kind < 7.5)
                {
                    ink = Mark(a.y+a.x*.70,.56,.056,feather)*smoothstep(.13,.41,a.x);
                    second = Mark(r,.31,.043,feather)*(1.0-smoothstep(.15,.43,a.x));
                    pearl *= .36;
                }
                else if (kind < 8.5)
                {
                    ink = Mark(chevron,0,.075,feather)*(1.0-smoothstep(.32,.68,a.x));
                    second = Capsule(p,float2(.25,-.38),float2(-.23,-.33),.054,feather)*.59;
                    pearl *= .59;
                }
                else
                {
                    ink = Mark(angular,.58,.063,feather)*smoothstep(.05,.35, abs(p.y*p.x)*3.2);
                    second = Mark(r,.33,.06,feather)*.68;
                    pearl *= .52;
                }

                // Source family contributes secondary engraving only. A reserved signal above
                // remains readable even with a different payload installed.
                float familyMark = 0;
                if ((kind > .5 && kind < 1.5) || (kind > 3.5 && kind < 4.5))
                {
                    if (family > 1.5 && family < 2.5)
                        familyMark = Capsule(float2(a.x,p.y),float2(.31,-.15),float2(.43,.02),.033,feather)*.58;
                    else if (family > 2.5 && family < 3.5)
                        familyMark = Mark(angular,.69+age*.17,.054,feather)*smoothstep(.17,.48,a.y);
                    else if (family > 3.5 && family < 4.5)
                        familyMark = Capsule(float2(a.x,p.y),float2(.57,-.24),float2(.38,.34),.043,feather);
                    else if (family > 4.5 && family < 5.5)
                        familyMark = Mark(length(p*float2(.88,1.21)),.59,.058,feather)*smoothstep(.23,.39,a.x);
                    else if (family > 5.5 && family < 6.5)
                        familyMark = Mark(a.x+a.y,.75,.043,feather)*smoothstep(.11,.35,a.x);
                    else if (family > 6.5 && family < 7.5)
                        familyMark = Mark(angular,.70,.043,feather)*smoothstep(.15,.43,abs(p.x*p.y)*3.4);
                    else if (family > 7.5)
                        familyMark = Mark(r,.70,.044,feather)*smoothstep(.21,.45,a.y);
                }

                float note = _HitAccent.w;
                float stamp = 0;
                if (note > .5 && note < 1.5) stamp = Mark(angular,.76,.045,feather)*smoothstep(.21,.41,a.y);
                else if (note > 1.5 && note < 2.5) stamp = Capsule(p,float2(.26,.13),float2(.57,.53),.046,feather);
                else if (note > 2.5 && note < 3.5) stamp = Mark(a.x,.65,.052,feather)*(1.0-smoothstep(.18,.48,a.y));
                else if (note > 3.5 && note < 4.5) stamp = Capsule(p,float2(-.47,-.25),float2(.49,.39),.035,feather)*smoothstep(.22,.72,r);
                else if (note > 4.5 && note < 5.5) stamp = Mark(a.y+a.x*.82,.73,.043,feather)*smoothstep(.22,.53,a.x);
                else if (note > 5.5) stamp = Mark(angular,.70,.043,feather)*(1.0-smoothstep(.33,.56,a.y));

                // Fast ignition turns into a narrow engraved afterimage. A dark
                // edge gives it definition against ivory walls without a giant bloom.
                float crest = 1.0 - smoothstep(0,.27,age);
                float settle = 1.0 - smoothstep(.13,1.0,age);
                float quietLimit = lerp(1.0,.63,quiet);
                float wave = Mark(angular,.31+.53*age,.044,feather)
                           * smoothstep(.15,.47,a.y) * crest * (1.0-quiet);
                if (kind < .5 || (kind > 5.5 && kind < 6.5) || (kind > 7.5 && kind < 8.5))
                    wave *= .22;
                float contour = saturate(ink*.89 + second*.60 + familyMark*.43);
                half chrome = pearl*crest*.85h;
                half rim = wave*.30h;
                half matte = contour * settle;
                half3 finish = _HitInk.rgb * matte * (.84+crest*.40)
                             + lerp(_HitInk.rgb,half3(1,.97,.87),.72)*chrome
                             + _HitAccent.rgb*(stamp*.57*settle + rim*.39);
                half opacity = min(.91,(matte + chrome + rim + stamp*.52*settle));
                return half4(finish * (stay * quietLimit), opacity * stay * quietLimit);
            }
            ENDHLSL
        }
    }
}
