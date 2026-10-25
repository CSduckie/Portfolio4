Shader "MirrorOfLife/Mirror Feed Monitor"
{
    Properties
    {
        [NoScaleOffset] _MirrorTexture("Existing Mirror RenderTexture", 2D) = "black" {}
        [HideInInspector] _SourceRect("Source Crop (XYWH)", Vector) = (0,0,1,1)
        [HideInInspector] _ContentRect("Fitted Screen Area (XYWH)", Vector) = (0,0,1,1)
        [HideInInspector] _FeedAvailable("Feed Available", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Unlit" }
        Pass
        {
            Name "MirrorFeed"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MirrorTexture);
            SAMPLER(sampler_MirrorTexture);
            CBUFFER_START(UnityPerMaterial)
                float4 _SourceRect;
                float4 _ContentRect;
                float _FeedAvailable;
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
                float2 imageUV = (input.uv - _ContentRect.xy) / max(_ContentRect.zw, float2(.0001, .0001));
                if (_FeedAvailable < .5 || any(imageUV < 0) || any(imageUV > 1))
                    return half4(0, 0, 0, 1);
                float2 sourceUV = _SourceRect.xy + imageUV * _SourceRect.zw;
                return half4(SAMPLE_TEXTURE2D(_MirrorTexture, sampler_MirrorTexture, sourceUV).rgb, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
