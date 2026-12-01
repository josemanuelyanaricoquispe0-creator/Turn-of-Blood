Shader "TurnOfBlood/V013 Hospital Lit"
{
 Properties
 {
  _BaseColor("Base",Color)=(.5,.5,.5,1)
  _BaseMap("Base texture",2D)="white"{}
  _GrimeMap("Grime",2D)="white"{}
  _HeightMap("Height",2D)="gray"{}
  _EmissionColor("Emission",Color)=(0,0,0,1)
  _Metallic("Metallic",Range(0,1))=0
  _Smoothness("Smoothness",Range(0,1))=.2
  _Mode("Mode",Float)=0
  _GrimeStrength("Grime strength",Range(0,1))=0
  _TexScale("Texture scale",Float)=1
  _MapSpace("Triplanar",Float)=0
  _Cutoff("Alpha cutoff",Range(0,1))=0
 }
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Cull Off
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
  TEXTURE2D(_GrimeMap); SAMPLER(sampler_GrimeMap);
  TEXTURE2D(_HeightMap); SAMPLER(sampler_HeightMap);
  CBUFFER_START(UnityPerMaterial)
   half4 _BaseColor,_EmissionColor;
   float4 _BaseMap_ST;
   half _Metallic,_Smoothness,_Mode,_GrimeStrength,_TexScale,_MapSpace,_Cutoff;
  CBUFFER_END
  struct A { float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
  struct V { float4 p:SV_POSITION;float3 ws:TEXCOORD0;half3 nw:TEXCOORD1;float2 uv:TEXCOORD2;float3 b:TEXCOORD3;half3 bn:TEXCOORD4;half fog:TEXCOORD5;UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
  half3 Weights(half3 n){half3 w=pow(abs(n),4);return w/max(dot(w,1),.0001);}
  half4 TriBase(float3 p,half3 w){return SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.yz)*w.x+SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xz)*w.y+SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xy)*w.z;}
  half3 Dirt(float3 p,half3 w){return SAMPLE_TEXTURE2D(_GrimeMap,sampler_GrimeMap,p.yz).rgb*w.x+SAMPLE_TEXTURE2D(_GrimeMap,sampler_GrimeMap,p.xz).rgb*w.y+SAMPLE_TEXTURE2D(_GrimeMap,sampler_GrimeMap,p.xy).rgb*w.z;}
  V Vert(A i){V o=(V)0;UNITY_SETUP_INSTANCE_ID(i);UNITY_TRANSFER_INSTANCE_ID(i,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.ws=TransformObjectToWorld(i.p.xyz);o.p=TransformWorldToHClip(o.ws);o.nw=TransformObjectToWorldNormal(i.n);o.uv=TRANSFORM_TEX(i.uv,_BaseMap);o.b=float3(-i.p.x,-i.p.z,i.p.y);o.bn=float3(-i.n.x,-i.n.z,i.n.y);o.fog=ComputeFogFactor(o.p.z);return o;}
  ENDHLSL
  Pass
  {
   Name "ForwardLit"
   Tags{"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile_fog
   half4 Frag(V i):SV_Target
   {
    UNITY_SETUP_INSTANCE_ID(i);half3 w=Weights(i.bn);
    half4 tex=_MapSpace>.5?TriBase(i.b*_TexScale,w):SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
    if(_Cutoff>0)clip(tex.a-_Cutoff);
    half3 col=_BaseColor.rgb*tex.rgb;
    if(_Mode>.5&&_Mode<1.5){float h=i.ws.y-floor(i.ws.y/3.6)*3.6;col=h<1.20?half3(.14,.22,.185):half3(.48,.46,.37);}
    if(_Mode>1.5){float check=fmod(abs(floor(i.b.x*2)+floor(i.b.y*2)),2);col=lerp(half3(.145,.16,.145),half3(.20,.22,.19),check);}
    if(_GrimeStrength>0)col*=lerp(half3(1,1,1),Dirt(i.b*_TexScale,w),_GrimeStrength);
    InputData d=(InputData)0;d.positionWS=i.ws;d.normalWS=normalize(i.nw);d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.ws);d.shadowCoord=TransformWorldToShadowCoord(i.ws);d.bakedGI=SampleSH(d.normalWS);d.vertexLighting=VertexLighting(i.ws,d.normalWS);d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);d.shadowMask=half4(1,1,1,1);
    SurfaceData s=(SurfaceData)0;s.albedo=col;s.metallic=_Metallic;s.specular=.04;s.smoothness=_Smoothness;s.normalTS=half3(0,0,1);s.occlusion=1;s.alpha=1;s.emission=_EmissionColor.rgb;
    half4 color=UniversalFragmentPBR(d,s);color.rgb=MixFog(color.rgb,i.fog);return color;
   }
   ENDHLSL
  }
  Pass
  {
   Name "ShadowCaster"
   Tags{"LightMode"="ShadowCaster"}
   ZWrite On ZTest LEqual ColorMask 0
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex ShadowVert
   #pragma fragment ShadowFrag
   #pragma multi_compile_instancing
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   float3 _LightDirection,_LightPosition;
   V ShadowVert(A i){V o=Vert(i);float3 dir=_LightDirection;
   #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    dir=normalize(_LightPosition-o.ws);
   #endif
    o.p=TransformWorldToHClip(ApplyShadowBias(o.ws,o.nw,dir));
   #if UNITY_REVERSED_Z
    o.p.z=min(o.p.z,o.p.w*UNITY_NEAR_CLIP_VALUE);
   #else
    o.p.z=max(o.p.z,o.p.w*UNITY_NEAR_CLIP_VALUE);
   #endif
    return o;}
   half4 ShadowFrag(V i):SV_Target{UNITY_SETUP_INSTANCE_ID(i);if(_Cutoff>0){half4 tex=_MapSpace>.5?TriBase(i.b*_TexScale,Weights(i.bn)):SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);clip(tex.a-_Cutoff);}return 0;}
   ENDHLSL
  }
 }
}
