// The laser's glass sleeve: a clear tube exactly as wide as the hit band, drawn as thin iridescent edges and a faint fill.
// The mesh is a unit tube along +Z (radius 1, length 1); the object is scaled to (BeamRadius, BeamRadius, range).
// _Reach (0..1) unrolls it forward on ignition with a bright front band; _Tail (0..1) withdraws it from the muzzle on release.
// The edges use the view direction across the tube, so they stay two thin lines even when the beam is seen almost end-on.
Shader "HandFleet/LaserSleeve"
{
    Properties
    {
        _Color ("Fill", Color) = (0.45,0.92,1,1)
        _Intensity ("Intensity", Float) = 1
        _Reach ("Unrolled", Range(0,1)) = 1
        _Tail ("Withdrawn", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Pass
        {
            Name "LaserSleeve"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity, _Reach, _Tail;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 axisWS : TEXCOORD2; float along : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                ZERO_INITIALIZE(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.axisWS = normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.along = v.positionOS.z;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                clip(_Reach - i.along); clip(i.along - _Tail);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 across = v - i.axisWS * dot(v, i.axisWS);
                // How side-on the eye sees the tube here (1 = side-on, 0 = straight down its length).
                half sideOn = saturate(sqrt(dot(across, across)) * 3.0);
                across *= rsqrt(max(dot(across, across), 1e-6));
                float facing = abs(dot(normalize(i.normalWS), across));
                half edge = pow(1.0h - (half)facing, 8.0h);
                half3 film = ThinFilm(i.along * 9.0 - _Time.y * 0.7 + facing * 0.6);
                half3 colour = film * edge * 1.1h + _Color.rgb * (0.012h + 0.15h * edge) * sideOn;
                // The front of the unrolling sleeve and the withdrawing back end are bright rings.
                half front = saturate(1.0h - abs(i.along - _Reach) / 0.012h) * step(_Reach, 0.999);
                half back = saturate(1.0h - abs(i.along - _Tail) / 0.012h) * step(0.001, _Tail);
                colour += (front + back) * lerp(_Color.rgb, 1.0h, 0.6h) * (0.4h + edge);
                // Fade out toward the arena edge instead of ending in a hard cap.
                colour *= saturate((1.0h - i.along) / 0.35h);
                return half4(colour * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
