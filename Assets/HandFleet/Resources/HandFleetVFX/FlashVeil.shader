// The flash veil: a liquid-silver thin film clinging to the Kestrel's hull while it cannot be hurt.
// Drawn on a copy of each hull part, pushed out by _Inflate. Its colour drains from the nose to the tail as _Drain goes 0 -> 1,
// so the moving edge is the timer. _RipplePos/_RippleAge add a ring where a shot skates off. Additive.
Shader "HandFleet/FlashVeil"
{
    Properties
    {
        _Alpha ("Visibility", Range(0,1)) = 1
        _Inflate ("Push out along normals (m)", Float) = 0.0007
        _Drain ("Drained share", Range(0,1)) = 0
        _Nose ("Nose point (world)", Vector) = (0,0,1,0)
        _Tail ("Tail point (world)", Vector) = (0,0,0,0)
        _RipplePos ("Ripple point (world)", Vector) = (0,0,0,0)
        _RippleAge ("Seconds since the ripple (negative: none)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" "IgnoreProjector"="True" }
        Pass
        {
            Name "FlashVeil"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Alpha, _Inflate, _Drain, _RippleAge;
                float4 _Nose, _Tail, _RipplePos;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                ZERO_INITIALIZE(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz) + n * _Inflate;
                o.positionWS = p; o.normalWS = n; o.positionCS = TransformWorldToHClip(p);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float facing = abs(dot(n, v));
                float3 axis = _Nose.xyz - _Tail.xyz;
                float t = saturate(dot(i.positionWS - _Tail.xyz, axis) / max(dot(axis, axis), 1e-6)); // 0 tail .. 1 nose
                float edge = 1.0 - _Drain;                 // the nose clears first
                float coat = saturate((edge - t) / 0.08);  // still coated behind the edge
                float band = exp(-pow((edge - t) / 0.05, 2.0));
                half3 film = ThinFilm(0.2 + (1.0 - facing) * 0.7 + t * 0.9 + _Time.y * 0.35);
                half3 silver = lerp(half3(0.55, 0.58, 0.62), film, 0.65);
                half3 colour = silver * (0.18 + 0.55 * pow(1.0 - facing, 2.0)) * coat + film * band * 0.9;
                if (_RippleAge >= 0.0)
                {
                    float d = distance(i.positionWS, _RipplePos.xyz);
                    float ring = exp(-pow((d - _RippleAge * 0.25) / 0.004, 2.0)) * saturate(1.0 - _RippleAge / 0.3);
                    colour += film * ring * 1.5;
                }
                return half4(colour * _Alpha, 0);
            }
            ENDHLSL
        }
    }
}
