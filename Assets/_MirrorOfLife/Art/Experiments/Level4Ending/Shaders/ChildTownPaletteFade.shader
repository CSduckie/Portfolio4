Shader "MirrorOfLife/Experiments/Level4Ending/ChildTownPaletteFade"
{
 Properties {
  _BaseMap("Palette",2D)="white"{}
  _BaseColor("Tint",Color)=(1,1,1,1)
  _Haze("Distance haze",Range(0,1))=0
  _WorldBrick("World aligned brick UV",Float)=0
  [HideInInspector] _SrcBlend("Source blend",Float)=1
  [HideInInspector] _DstBlend("Destination blend",Float)=0
  [HideInInspector] _SrcBlendAlpha("Source alpha blend",Float)=1
  [HideInInspector] _DstBlendAlpha("Destination alpha blend",Float)=0
  [HideInInspector] _ZWrite("Depth write",Float)=1
 }
 SubShader {
  Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
  Pass {
   Tags {"LightMode"="UniversalForward"}
   Cull Off
   // ElderHiddenRoute changes these states on runtime material instances only.
   Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
   ZWrite [_ZWrite]
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST; half4 _BaseColor; half _Haze; half _WorldBrick;
    float _SrcBlend; float _DstBlend; float _SrcBlendAlpha; float _DstBlendAlpha; float _ZWrite;
   CBUFFER_END
   struct Attributes {float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0;};
   struct Varyings {float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float2 uv:TEXCOORD1; float3 positionWS:TEXCOORD2;};
   Varyings vert(Attributes v) {Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.positionWS=TransformObjectToWorld(v.positionOS.xyz); o.normalWS=TransformObjectToWorldNormal(v.normalOS); o.uv=TRANSFORM_TEX(v.uv,_BaseMap); return o;}
   half4 frag(Varyings v):SV_Target {
    float2 uv=lerp(v.uv,v.positionWS.xy*.25,_WorldBrick);
    half3 color=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb*_BaseColor.rgb;
    half lighting=.82h+.42h*saturate(dot(normalize(v.normalWS),normalize(float3(-.45,.72,-.55))));
    return half4(lerp(color*lighting*half3(1.07,1.025,.95),half3(.63,.79,.82),_Haze),_BaseColor.a);
   }
   ENDHLSL
  }
 }
}
