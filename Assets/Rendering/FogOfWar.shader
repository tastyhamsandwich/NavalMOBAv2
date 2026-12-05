// Full-screen fog of war, driven by FogOfWarRendererFeature and FogOfWarView.
// Each pixel's world position comes from scene depth, or from the sea plane where depth
// is empty (the water is transparent and writes none). Pixels outside every vision
// circle are dimmed, desaturated and tinted, never replaced, so terrain stays readable.
Shader "Hidden/NavalMOBA/FogOfWar"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "FogOfWar"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // Must match FogOfWarView.MaxVisionCircles.
            #define MAX_VISION_CIRCLES 64

            // Globals from FogOfWarView. xy = world XZ of the source, z = radius in metres.
            float4 _FogOfWarCircles[MAX_VISION_CIRCLES];
            int _FogOfWarCircleCount;
            float _FogOfWarSeaLevel;

            // Material properties from FogOfWarRendererFeature.
            half4 _FogTint;
            half _FogBrightness;
            half _FogDesaturation;
            float _FogEdgeSoftness;

            bool TryGetSurfacePosition(float2 uv, out float3 positionWS)
            {
                float deviceDepth = SampleSceneDepth(uv);

            #if UNITY_REVERSED_Z
                bool hitsGeometry = deviceDepth > 0.00001;
                const float nearDepth = 1.0;
                const float farDepth = 0.0;
            #else
                deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, deviceDepth);
                bool hitsGeometry = deviceDepth < 0.99999;
                const float nearDepth = UNITY_NEAR_CLIP_VALUE;
                const float farDepth = 1.0;
            #endif

                if (hitsGeometry)
                {
                    positionWS = ComputeWorldSpacePosition(uv, deviceDepth, UNITY_MATRIX_I_VP);
                    return true;
                }

                // No opaque geometry here: intersect the view ray with the sea plane instead.
                float3 nearWS = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                float3 farWS = ComputeWorldSpacePosition(uv, farDepth, UNITY_MATRIX_I_VP);
                float3 ray = farWS - nearWS;
                positionWS = farWS;

                if (abs(ray.y) < 1e-5)
                {
                    return false;
                }

                float t = (_FogOfWarSeaLevel - nearWS.y) / ray.y;

                if (t < 0.0)
                {
                    // Looking above the horizon. Sky is never observed.
                    return false;
                }

                positionWS = nearWS + ray * t;
                return true;
            }

            float ComputeVisibility(float3 positionWS)
            {
                float visibility = 0.0;
                int count = min(_FogOfWarCircleCount, MAX_VISION_CIRCLES);

                [loop]
                for (int i = 0; i < count; i++)
                {
                    float4 circle = _FogOfWarCircles[i];
                    float distanceToSource = distance(positionWS.xz, circle.xy);
                    float softness = max(min(_FogEdgeSoftness, circle.z), 0.01);
                    visibility = max(visibility, 1.0 - smoothstep(circle.z - softness, circle.z, distanceToSource));
                }

                return visibility;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord.xy;
                half4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, _BlitMipLevel);

                float3 positionWS;
                float visibility = TryGetSurfacePosition(uv, positionWS) ? ComputeVisibility(positionWS) : 0.0;

                half luminance = dot(color.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 fogged = lerp(color.rgb, luminance.xxx, _FogDesaturation) * _FogTint.rgb * _FogBrightness;

                return half4(lerp(fogged, color.rgb, visibility), color.a);
            }
            ENDHLSL
        }
    }
}
