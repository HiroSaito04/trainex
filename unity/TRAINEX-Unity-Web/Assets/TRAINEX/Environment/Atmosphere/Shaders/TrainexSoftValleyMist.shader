Shader "TRAINEX/Atmosphere/Soft Valley Mist" {
 Properties {
 _Tint("Mist tint",Color)=(.76,.74,.69,1)
 _Opacity("Opacity",Range(0,.18))=.045
 _SunDirection("Sun direction",Vector)=(0,1,0,0)
 _BeamMode("Beam mode",Float)=0
 }
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" } Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 Pass { CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.0
 #include "UnityCG.cginc"
 float4 _Tint; float _Opacity; float4 _SunDirection; float _BeamMode;
 struct app {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
 struct vary {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;};
 vary vert(app v){vary o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
 half4 frag(vary i):SV_Target {
  float2 uv=i.uv;float3 sunlight=normalize(_SunDirection.xyz+float3(0,.0001,0));
  float3 view=normalize(i.world-_WorldSpaceCameraPos);float dist=distance(i.world,_WorldSpaceCameraPos);
  float forwardScatter=pow(saturate(dot(view,sunlight)),4);
  float fade=smoothstep(45,95,dist)*(1-smoothstep(210,360,dist));
  float x=abs(uv.x*2-1);
  if(_BeamMode>.5){
   float edge=pow(saturate(1-x*x),2.8)*(1-smoothstep(.72,1,x));
   float ends=smoothstep(0,.20,uv.y)*(1-smoothstep(.57,1,uv.y));
   float shimmer=.86+.14*sin(dot(i.world,float3(.041,.032,.029))-_Time.y*.19);
   float alpha=edge*ends*fade*shimmer*_Opacity*(.40+.60*forwardScatter)*.75;
   return half4(lerp(_Tint.rgb,float3(1,.89,.71),forwardScatter*.55),saturate(alpha));
  }
  float shape=(1-smoothstep(.16,1,x))*smoothstep(0,.18,uv.y)*(1-smoothstep(.22,1,uv.y));
  float noise=.65+.19*sin(i.world.x*.052+i.world.z*.031+_Time.y*.12)+.12*sin(i.world.x*.117-i.world.z*.08-_Time.y*.08);
  return half4(lerp(_Tint.rgb,float3(.98,.88,.73),forwardScatter*.25),saturate(shape*noise*_Opacity*fade));
 }
 ENDCG } }
 Fallback Off
}
