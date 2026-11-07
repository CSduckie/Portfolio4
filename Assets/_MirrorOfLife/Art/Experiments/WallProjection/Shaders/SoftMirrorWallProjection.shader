Shader "MirrorOfLife/Experiments/Soft Mirror Wall Projection"
{
    Properties
    {
        [NoScaleOffset] _MirrorTexture("Live Mirror Image", 2D) = "black" {}
        _BlurRadius("Defocus Radius (Source Pixels)", Range(0, 30)) = 12
        _Opacity("Projection Opacity", Range(0, 1)) = 0.65
        _Brightness("Projection Brightness", Range(0.1, 2)) = 1.15
        _Saturation("Projection Saturation", Range(0, 1)) = 0.75
        _Contrast("Projection Contrast", Range(0, 1)) = 0.78
        _EdgeFeather("Soft Edge Width", Range(0.001, 0.2)) = 0.045
        _Tint("Projection Tint", Color) = (1, 0.98, 0.93, 1)
        [HideInInspector] _SourceRect("Source Crop (XYWH)", Vector) = (0,0,1,1)
        [HideInInspector] _ContentRect("Fitted Image Area (XYWH)", Vector) = (0,0,1,1)
        [HideInInspector] _FeedAvailable("Feed Available", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Unlit" }
        Pass
        {
            Name "SoftWallProjection"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MirrorTexture);
            SAMPLER(sampler_MirrorTexture);
            float4 _MirrorTexture_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _SourceRect;
                float4 _ContentRect;
                half4 _Tint;
                float _FeedAvailable;
                float _BlurRadius;
                half _Opacity;
                half _Brightness;
                half _Saturation;
                half _Contrast;
                float _EdgeFeather;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = (input.uv - _ContentRect.xy) / max(_ContentRect.zw, float2(.0001, .0001));
                if (_FeedAvailable < .5 || any(uv < 0) || any(uv > 1)) return 0;
                float2 sourceUV = _SourceRect.xy + uv * _SourceRect.zw;
                float2 texel = abs(_MirrorTexture_TexelSize.xy);
                float2 minimumUV = _SourceRect.xy + texel * .5;
                float2 maximumUV = _SourceRect.xy + _SourceRect.zw - texel * .5;
                float blurMip = log2(max(1.0, _BlurRadius * .5));
                half3 blurred = 0;
                float total = 0;
                // A small Gaussian kernel softens the live texture without a second camera.
                [unroll] for (int y = -2; y <= 2; y++)
                {
                    [unroll] for (int x = -2; x <= 2; x++)
                    {
                        float weight = exp(-.5 * (x * x + y * y));
                        float2 sampleUV = clamp(sourceUV + float2(x,y) * texel * _BlurRadius * .5, minimumUV, maximumUV);
                        // Prefiltered mip samples prevent separated ghost copies at larger blur radii.
                        blurred += SAMPLE_TEXTURE2D_LOD(_MirrorTexture, sampler_MirrorTexture, sampleUV, blurMip).rgb * weight;
                        total += weight;
                    }
                }
                blurred /= total;
                half luminance = dot(blurred, half3(.2126,.7152,.0722));
                blurred = lerp(luminance.xxx, blurred, _Saturation);
                blurred = max(0, (blurred - .5) * _Contrast + .5) * _Brightness * _Tint.rgb;
                float2 distanceToEdge = min(uv, 1 - uv);
                half edge = smoothstep(0, _EdgeFeather, distanceToEdge.x) * smoothstep(0, _EdgeFeather, distanceToEdge.y);
                // The lit wall remains visible through the image, including its paint colour.
                return half4(blurred, edge * _Opacity * _Tint.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
