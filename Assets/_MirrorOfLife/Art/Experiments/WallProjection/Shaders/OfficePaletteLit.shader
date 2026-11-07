Shader "MirrorOfLife/Projection Test/Office Palette Lit"
{
    Properties
    {
        _BaseMap ("Palette", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Haze ("Distance haze", Range(0,1)) = 0
        _WorldBrick ("World aligned brick UV", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonLighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Haze, _WorldBrick;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                half3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float2 uv = lerp(v.uv, v.positionWS.xy * .25, _WorldBrick);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
                half3 normal = normalize(v.normalWS);
                half ambient = .86h + .31h * saturate(dot(normal, normalize(half3(-.45h,.72h,-.55h))));
                InputData inputData = (InputData)0;
                inputData.positionWS = v.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
                half3 lightSum = 0;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, v.positionWS);
                    #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(lamp.layerMask, GetMeshRenderingLayer()))
                    #endif
                    {
                        half diffuse = .20h + .80h * saturate(dot(normal, lamp.direction));
                        lightSum += lamp.color * lamp.distanceAttenuation * diffuse;
                    }
                LIGHT_LOOP_END
                // Smoothly compress overlapping overhead lights to keep pale paper and walls legible.
                half3 irradiance = ambient + (.90h * lightSum) / (.90h + lightSum);
                return half4(lerp(albedo * irradiance, half3(.63h,.79h,.82h), _Haze), 1);
            }
            ENDHLSL
        }
    }
}
