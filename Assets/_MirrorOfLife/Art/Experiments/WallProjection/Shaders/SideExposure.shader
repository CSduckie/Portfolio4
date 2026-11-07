Shader "MirrorOfLife/Projection Test/Side Exposure"
{
    Properties { _Exposure ("2D Exposure (EV)", Range(0, 1)) = 0.35 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            // Add a fraction of the current linear color, preserving black and alpha.
            Blend DstColor One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Exposure;
            CBUFFER_END
            half4 Frag(Varyings input) : SV_Target
            {
                return half4((exp2(_Exposure) - 1.0).xxx, 0);
            }
            ENDHLSL
        }
    }
}
