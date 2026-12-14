Shader "Ashen/Forge"
{
 Properties { _Motion("March", Vector) = (0,0,0,0) }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  struct In { float4 p:POSITION; float3 n:NORMAL; half4 c:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
  UNITY_INSTANCING_BUFFER_START(Actors)
    UNITY_DEFINE_INSTANCED_PROP(float4, _Motion)
  UNITY_INSTANCING_BUFFER_END(Actors)
  float3 bend(float3 p,float a,float4 data)
  {
    float phase=data.y;
    float tag=round(a*255);
    float sway=sin(phase)*data.x;
    if(tag==100 || tag==150)
    {
      float stride=(tag==100?1:-1)*sway;
      p.z+=stride*max(0,.58-p.y*.51);
      p.y+=max(0,(tag==100?1:-1)*cos(phase))*.16*data.x;
    }
    else if(tag==50 || tag==200){p.z+=sway*(tag==50?-.13:.13);}
    else if(tag==10)
    {
      float c=cos(data.z),s=sin(data.z);
      p.xz=float2(c*p.x-s*p.z,c*p.z+s*p.x);
    }
    p.y+=.045*abs(sway);
    return p;
  }
  ENDHLSL
  Pass
  {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   struct V {float4 p:SV_POSITION; half3 rgb:COLOR; float fog:TEXCOORD0;};
   V vert(In i)
   {
     UNITY_SETUP_INSTANCE_ID(i);
     float4 data=UNITY_ACCESS_INSTANCED_PROP(Actors,_Motion);
     float3 pos=TransformObjectToWorld(bend(i.p.xyz,i.c.a,data));
     float3 n=TransformObjectToWorldNormal(i.n);
     float3 view=GetWorldSpaceNormalizeViewDir(pos);
     Light sun=GetMainLight();
     half3 col=i.c.rgb;
     #ifndef UNITY_COLORSPACE_GAMMA
       col=SRGBToLinear(col);
     #endif
     half ndl=saturate(dot(n,sun.direction)*.85+.15);
     half3 l=half3(.32,.355,.42)+.13*n.y+ndl*sun.color;
     half rim=pow(1-saturate(dot(n,view)),3);
     half spec=pow(saturate(dot(n,normalize(sun.direction+view))),18);
     V o;
     float glow=(i.c.b>.78 && i.c.g>.75 && i.c.r<.35 || i.c.r>.94 && i.c.g>.53 && i.c.b<.18)?.38:0;
     o.rgb=col*(l+glow)+spec*(.08+.18*col)+rim*half3(.095,.090,.085)+data.w*half3(.52,.25,.11);
     o.p=TransformWorldToHClip(pos);o.fog=ComputeFogFactor(o.p.z);return o;
   }
   half4 frag(V i):SV_Target{return half4(MixFog(i.rgb,i.fog),1);}
   ENDHLSL
  }
  Pass
  {
   Name "ShadowCaster"
   Tags {"LightMode"="ShadowCaster"}
   ColorMask 0
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_instancing
   float4 vert(In i):SV_POSITION
   {
    UNITY_SETUP_INSTANCE_ID(i);
    return TransformObjectToHClip(bend(i.p.xyz,i.c.a,UNITY_ACCESS_INSTANCED_PROP(Actors,_Motion)));
   }
   half4 frag():SV_Target {return 0;}
   ENDHLSL
  }
 }
}
