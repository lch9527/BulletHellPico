// Enemy fire as solid glossy beads: opaque and unlit, so the edge of the bead is the edge of the danger (no halo).
// Lit by hand: the sun key, a little teal bounce from the planet, a darker limb with a thin hot outline, and a tight specular
// point (one from the sun, one held toward the eye so every bead shows it). _Core = 1 is the shot's lighter nose.
Shader "HandFleet/EnemyBead"
{
    Properties
    {
        _Color ("Body", Color) = (1,0.3,0.5,1)
        _Hot ("Hot", Color) = (1,0.8,0.86,1)
        _SunDir ("Sun direction (world)", Vector) = (-0.7,0.53,0.49,0)
        _Core ("Flat hot nose", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "IgnoreProjector"="True" }
        Pass
        {
            Name "EnemyBead"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Hot, _SunDir;
                float _Core;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                ZERO_INITIALIZE(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS), v = GetWorldSpaceNormalizeViewDir(i.positionWS), sun = normalize(_SunDir.xyz);
                half facing = saturate(dot(n, v));
                half key = saturate(dot(n, sun) * 0.6h + 0.4h);
                half bounce = saturate(dot(n, normalize(float3(0.55, -0.45, 0.7))));
                half3 body = lerp(_Color.rgb, _Hot.rgb, _Core * 0.3h);
                half3 colour = body * (0.45h + 0.6h * key) + half3(0.2h, 0.55h, 0.6h) * bounce * 0.15h;
                colour *= 1.0h - 0.4h * pow(1.0h - facing, 3.0h);
                colour += _Hot.rgb * pow(1.0h - facing, 9.0h) * 0.9h;
                half spec = pow(saturate(dot(reflect(-v, n), sun)), 60.0h) * 1.5h
                          + pow(saturate(dot(n, normalize(v + float3(0, 0.6, 0)))), 70.0h) * 0.9h;
                return half4(colour + spec.xxx, 1);
            }
            ENDHLSL
        }
    }
}
