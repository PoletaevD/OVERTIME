Shader "OVERTIME/Meridian Exhibit"
{
    Properties
    {
        [HideInInspector] _ExhibitPortal ("Side, sill, head, centre", Vector) = (9, .71, 7.1, 12)
        [HideInInspector] _ExhibitRoomBox ("Room box", Vector) = (9, 8, 24, 0)
        [HideInInspector] _ExhibitExposure ("Aperture, sign and daylight", Vector) = (2.1, 1, .5, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Exterior work"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4x4 _ExhibitRoomFromWorld;
                float4 _ExhibitPortal;
                float4 _ExhibitRoomBox;
                float4 _ExhibitExposure;
            CBUFFER_END

            struct Attributes
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                half4 paint : COLOR;
            };

            struct Varyings
            {
                float4 screen : SV_POSITION;
                float3 room : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 paint : TEXCOORD2;
                float3 local : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(input.pos);
                o.screen = TransformWorldToHClip(w);
                o.room = mul(_ExhibitRoomFromWorld, float4(w,1.0)).xyz;
                o.normal = mul((float3x3)_ExhibitRoomFromWorld, TransformObjectToWorldNormal(input.normal));
                o.paint = input.paint;
                o.local = input.pos;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = mul(_ExhibitRoomFromWorld, float4(GetCameraPositionWS(),1.0)).xyz;
                float side = _ExhibitExposure.y;
                float3 ray = i.room - eye;

                // Pack a real sight line through the selected glazing, not a mask stuck to the
                // sculpture. Other rooms, the vestibule, back side, and adjacent panes cannot see it.
                clip(_ExhibitRoomBox.x - .012 - abs(eye.x));
                clip(min(eye.y - .014, _ExhibitRoomBox.y - .014 - eye.y));
                clip(min(eye.z - .12, _ExhibitRoomBox.z - .12 - eye.z));
                float depth = ray.x * side;
                clip(depth - .001);
                float t = (_ExhibitPortal.x - eye.x) * side / max(depth, .001);
                clip(min(t, 1.0 - t) - .00001);
                float2 slot = eye.yz + ray.yz * t;
                clip(min(slot.x - _ExhibitPortal.y - .018, _ExhibitPortal.z - .018 - slot.x));
                clip(_ExhibitExposure.x - abs(slot.y - _ExhibitPortal.w));

                half3 n = normalize(i.normal);
                half3 v = normalize(-ray);
                half mark = floor(i.paint.a * 255.0h + .5h);
                half bronze = step(3.5h, mark) * (1.0h-step(7.5h, mark));
                half stock = step(12.5h, mark) * (1.0h-step(15.5h, mark));
                half lamp = 1.0h-step(.5h, abs(mark - 18.0h));
                half hour = saturate(.59h + _ExhibitExposure.z * .46h);
                half3 key = normalize(half3(-side * .67h, .62h, -.43h));
                half3 back = normalize(half3(side * .88h, .33h, .18h));
                half3 paperSky = lerp(half3(.58h,.74h,.86h), half3(1.04h,.91h,.72h), hour);
                half diffuse = saturate(dot(n,key));
                half bounce = dot(n,back) * .50h + .50h;
                half facing = 1.0h-saturate(dot(n,v));
                half3 r = reflect(-v,n);
                half satin = pow(saturate(dot(r,key)), lerp(19.0h,26.0h,bronze));
                half skyBand = smoothstep(.74h,.89h,r.y) * (.48h + .52h * facing);
                half brush = sin(i.local.y*217.0+i.local.z*73.0);
                half wear = brush * saturate(1.0 - fwidth(i.local.y) * 220.0) * bronze * .026h;
                half3 rgb = i.paint.rgb * (.34h + bounce * .28h + diffuse * paperSky * (.60h + .14h * stock) + wear);
                half3 glaze = lerp(half3(.65h,.82h,.90h),half3(.97h,.74h,.51h),bronze);
                rgb += glaze * (satin * (.10h + .24h * bronze) + skyBand * (.12h + .12h * bronze));
                rgb += .064h * glaze * facing * facing;
                rgb = lerp(rgb, i.paint.rgb * (.77h + .33h * hour), lamp);
                half height = saturate(i.room.y / max(_ExhibitRoomBox.y, 1.0));
                rgb *= lerp(.86h,1.0h,height);
                return half4(rgb,1.0h);
            }
            ENDHLSL
        }
    }
}
