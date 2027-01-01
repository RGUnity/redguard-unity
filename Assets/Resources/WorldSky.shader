Shader "Redguard/World Sky"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("Sky", 2D) = "black" {}
        [NoScaleOffset] _Sun ("Sun opacity", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_Clouds);
            SAMPLER(sampler_Clouds);
            TEXTURE2D(_Sun);
            SAMPLER(sampler_Sun);
            CBUFFER_START(UnityPerMaterial)
                float4 _FogRgb, _Plane, _Motion;
                float4 _SunCenter, _SunSize, _SunTint;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 ray : TEXCOORD0;
            };

            Varyings vert(float3 position : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position);
                output.ray = position;
                return output;
            }

            float SkyFog(float depth)
            {
                // Glide sky fog table, interpolated in reciprocal camera depth.
                float e = floor(log2(depth));
                float index = 4 * e + 8 * (1 - exp2(e) / depth);
                float density = 8 * clamp(index - 32, 0, 30) + 15 * saturate(index - 62);
                return (density + 1) / 256;
            }

            float3 SkyColor(float3 ray, float3 forward)
            {
                if (_Plane.z == 0) return _FogRgb.rgb;

                // Intersect the finite sky plane tilted 24 of 2048 angle steps.
                const float tilt = 24 * 6.28318530718 / 2048;
                float2 heading = forward.xz / max(length(forward.xz), 1e-6);
                float denominator = ray.y + tan(tilt) * dot(ray.xz, heading);
                if (abs(denominator) < 1e-6) return _FogRgb.rgb;
                float3 camera = _WorldSpaceCameraPos * 20;
                float distanceToPlane = (-_Plane.x - camera.y) / denominator;
                float depth = dot(ray, forward) * distanceToPlane;
                float2 plane = ray.xz * distanceToPlane;
                plane += (1 / cos(tilt) - 1) * dot(plane, heading) * heading;
                if (depth < 1 || depth > 65000 || any(abs(plane) > 65000)) return _FogRgb.rgb;

                // Undo the RGM Z origin shift and use the BSI's top-down row order.
                float2 center = float2(camera.x, camera.z + 16777215.0 / 256.0);
                float ticks = floor(max(0, _Time.y - _Motion.z) * (1193182.0 / 65536.0));
                float2 texels = (plane * (_Plane.y / 65000) + center * 0.009) * float2(1, -1);
                float2 uv = (texels + ticks * _Motion.xy) / _Plane.zw;
                float3 sky = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, uv, 0).rgb;
                return lerp(sky, _FogRgb.rgb, SkyFog(depth));
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.ray);
                float3 color = SkyColor(ray, -UNITY_MATRIX_V[2].xyz);

                // Project the camera-facing disc in view space, independently of sky fog.
                float3 sun = mul((float3x3)UNITY_MATRIX_V, _SunCenter.xyz);
                if (_SunSize.x > 0 && sun.z <= -1)
                {
                    float3 viewRay = mul((float3x3)UNITY_MATRIX_V, ray);
                    float2 offset = viewRay.xy * (sun.z / viewRay.z) - sun.xy;
                    float2 uv = 0.5 + offset * float2(1, -1) / _SunSize.xy;
                    if (all(uv >= 0) && all(uv <= 1))
                    {
                        float opacity = SAMPLE_TEXTURE2D_LOD(_Sun, sampler_Sun, uv, 0).r;
                        color = lerp(color, _SunTint.rgb, opacity);
                    }
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = SRGBToLinear(color);
                #endif
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
