// One shield layer: an almost invisible soap film around the Kestrel.
// At rest only its rim shows, brightest where the sun grazes it. A hit dents the film at _HitPos, sends interference
// rings across it, and (with _Pop > 0) tears it open from the dent. Additive, two-eye single-pass safe.
Shader "HandFleet/ShieldFilm"
{
    Properties
    {
        _Alpha ("Visibility", Range(0,1)) = 1
        _Intensity ("Intensity", Float) = 1
        _Rest ("Brightness at rest", Float) = 1
        _SunDir ("Direction toward the sun (world)", Vector) = (-0.7,0.53,0.49,0)
        _HitPos ("Hit point (world)", Vector) = (0,0,0,0)
        _HitAge ("Seconds since the hit (negative: none)", Float) = -1
        _Dent ("Dent depth (m)", Float) = 0.012
        _DentRadius ("Dent radius (m)", Float) = 0.035
        _RingSpeed ("Ring speed (m/s)", Float) = 0.9
        _Pop ("Tear progress", Range(0,1)) = 0
        _Reduced ("Reduced flashes", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Pass
        {
            Name "ShieldFilm"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            // Both sides: a shot usually lands on the far side of the bubble, seen through the near side.
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VfxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Alpha, _Intensity, _Rest, _HitAge, _Dent, _DentRadius, _RingSpeed, _Pop, _Reduced;
                float4 _SunDir, _HitPos;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                ZERO_INITIALIZE(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                // The bead presses the film in: deepest in the first 40 ms, eased back out by 350 ms.
                float hit = step(0.0, _HitAge);
                float press = hit * saturate(_HitAge / 0.04) * saturate(1.0 - (_HitAge - 0.04) / 0.31);
                float near = saturate(1.0 - distance(p, _HitPos.xyz) / max(_DentRadius, 1e-4));
                p -= n * _Dent * near * near * press;
                o.positionWS = p;
                o.normalWS = n;
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float facing = abs(dot(n, v));
                // At rest the film is almost invisible: a thin rim, and a sharp rainbow edge only where the sun grazes it.
                float rim = pow(1.0 - facing, 5.0) * 0.6;
                float sun = pow(saturate(dot(n, normalize(_SunDir.xyz))), 6.0) * pow(1.0 - facing, 4.0);
                float swirl = 0.07 * sin(i.positionWS.x * 41.0 + _Time.y * 1.3) + 0.07 * sin(i.positionWS.y * 37.0 - _Time.y * 0.9);
                half3 film = ThinFilm(0.35 + rim * 0.6 + swirl);
                half3 colour = film * (rim * 0.16 + sun * 0.9) * _Rest;

                float d = distance(i.positionWS, _HitPos.xyz);
                if (_HitAge >= 0.0)
                {
                    float age = _HitAge;
                    // Interference rings run outward from the dent, then fade by 700 ms. Reduced: half as bright, half as fast.
                    float speed = _RingSpeed * lerp(1.0, 0.5, _Reduced);
                    float front = age * speed + 1e-3;
                    float inside = saturate(1.0 - d / front);
                    float fade = saturate(1.0 - age / 0.7);
                    float bands = 0.5 + 0.5 * cos(d * 260.0 - age * 26.0);
                    float local = exp(-d / 0.05);   // strongest on the struck side, gone before the far side
                    colour += ThinFilm(d * 11.0 + age * 1.6) * bands * inside * fade * local * lerp(1.4, 0.7, _Reduced);
                    // A tiny white contact point for the first 60 ms (off when flashes are reduced).
                    colour += exp(-d * d / 4e-5) * saturate(1.0 - age / 0.06) * 3.0 * (1.0 - _Reduced);
                    // Tear: the film opens from the dent; its edge curls back as a bright line.
                    float tear = _Pop * 0.16;
                    if (_Pop > 0.0)
                    {
                        clip(d - tear);
                        colour += film * 1.2 * saturate(1.0 - (d - tear) / 0.004);
                    }
                }
                colour *= _Intensity * _Alpha;
                return half4(colour, saturate(rim * 0.04) * _Alpha);
            }
            ENDHLSL
        }
    }
}
