Shader "Ashen/GroundInk"
{
 SubShader{
 Tags{"Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent"}
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
 struct Vertex { float4 positionOS:POSITION;half4 c:COLOR;float2 uv:TEXCOORD0;};
 struct V{float4 positionCS:SV_POSITION;half4 c:COLOR;float2 uv:TEXCOORD0;};
 V vert(Vertex i){V o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;o.c=i.c;
 #ifndef UNITY_COLORSPACE_GAMMA
 o.c.rgb=SRGBToLinear(o.c.rgb);
 #endif
 return o;}
 half4 frag(V i):SV_Target {
  half4 c=i.c;
  if(i.uv.x<2)c.a*=saturate(1-dot(i.uv,i.uv));
  return c;
 }
 ENDHLSL
 }
 }
}
