Shader "TRAINEX/Sky/Daylight Clouds"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.20,0.43,0.70,1)
        _Horizon ("Horizon haze", Color) = (0.73,0.82,0.88,1)
        _Below ("Below horizon", Color) = (0.51,0.59,0.63,1)
        _CloudLight ("Cloud highlights", Color) = (0.97,0.98,1,1)
        _CloudShade ("Cloud underside", Color) = (0.60,0.67,0.76,1)
        _SunColor ("Sun halo", Color) = (1,0.94,0.80,1)
        _SunDirection ("Direction toward sun", Vector) = (0.4,0.75,0.3,0)
        _CloudNoise ("Periodic cloud density (linear)", 2D) = "gray" {}
        _Coverage ("Cumulus coverage", Range(0,1)) = 0.53
        _Cirrus ("High cloud amount", Range(0,1)) = 0.28
        _CloudScale ("Cloud pattern scale", Range(0.1,2)) = 0.62
        _Wind ("Cloud drift UV/second", Vector) = (0.0012,0.00055,0,0)
        _SunGlow ("Sun halo strength", Range(0,1)) = 0.28
        _VolcanoDirection ("Volcano world direction", Vector) = (0,0,0,0)
        _VolcanoRelief ("Mayon relief (RGBA)", 2D) = "black" {}
        _UseRelief ("Enable volcano", Float) = 0
        _VolcanoHeight ("Volcano angular height", Range(.04,.25)) = .17
        _VolcanoWidth ("Volcano half width", Range(.12,.6)) = .36
        _RayStrength ("Soft sunlight shafts", Range(0,.35)) = .23
        _Exposure ("Sky brightness", Range(0.5,1.5)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _CloudNoise, _VolcanoRelief;
            half4 _Zenith, _Horizon, _Below, _CloudLight, _CloudShade, _SunColor;
            float4 _SunDirection, _Wind, _VolcanoDirection;
            float _VolcanoHeight, _VolcanoWidth, _RayStrength, _UseRelief;
            half _Coverage, _Cirrus, _CloudScale, _SunGlow, _Exposure;
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.ray=mul((float3x3)unity_ObjectToWorld,v.vertex.xyz);
                return o;
            }
            // TRAINEX_CLOUD_HORIZON_V20: bounded perspective at low elevations.
            // Preserve the previous upper sky; gradually increase the spatial frequency
            // toward the horizon instead of stretching a flat cloud plane to infinity.
            float2 CloudPlane(float3 dir)
            {
                float elevation=max(dir.y,0.0);
                float denominator=0.19+elevation+0.31*smoothstep(0.08,0.48,elevation);
                return dir.xz/denominator;
            }
            half4 frag(v2f i) : SV_Target
            {
                float3 d=normalize(i.ray);
                float y=d.y;
                float3 sun=normalize(_SunDirection.xyz + float3(0,0.0001,0));
                half3 sky=lerp(_Horizon.rgb,_Zenith.rgb,pow(saturate(y),0.55));
                sky=lerp(sky,_Below.rgb,smoothstep(0.0,0.65,-y));
                half sunDot=saturate(dot(d,sun));
                half visibleSun=smoothstep(0,0.04,sun.y);
                half halo=pow(sunDot,18)*_SunGlow*visibleSun;
                sky+=_SunColor.rgb*halo;
                // The existing periodic, mipmapped texture remains continuous at every bearing.
                // A finite projection and narrow horizon fade avoid a blank lower sky band.
                float2 plane=CloudPlane(d);
                float2 drift=_Wind.xy*_Time.y;
                float2 uv=plane*(_CloudScale*2.25)+drift;
                float2 highUV=plane*(_CloudScale*1.45)*float2(0.65,1.8)+drift*0.53+float2(0.27,0.41);
                half high=tex2D(_CloudNoise,highUV).g;
                float skyFade=smoothstep(0.002,0.085,y);
                float distanceHaze=smoothstep(0.015,0.42,y);
                // Thin distant cloud banks, soft and pale rather than a white horizon wall.
                half veil=smoothstep(0.43,0.77,high)*(_Cirrus+0.12*(1-distanceHaze))*skyFade;
                half3 highCloud=lerp(_Horizon.rgb,_CloudLight.rgb,0.42+0.58*distanceHaze);
                sky=lerp(sky,highCloud,veil);
                half density=tex2D(_CloudNoise,uv).r;
                half threshold=lerp(0.82,0.23,_Coverage);
                // Slightly fuller distant cloud cover, with the original coverage aloft.
                half localThreshold=threshold-0.065*(1-distanceHaze);
                half opacity=smoothstep(localThreshold,localThreshold+0.19,density)*skyFade;
                // Offset sample approximates brighter sun-facing cloud edges.
                half offsetDensity=tex2D(_CloudNoise,uv+sun.xz*0.021).r;
                half shade=saturate(0.68+(density-offsetDensity)*2.3-(density-threshold)*0.64);
                half3 cloud=lerp(_CloudShade.rgb,_CloudLight.rgb,shade);
                cloud=lerp(_Horizon.rgb,cloud,0.38+0.62*distanceHaze);
                half disk=smoothstep(0.99970,0.99996,sunDot)*visibleSun;
                sky+=_SunColor.rgb*disk*0.75;
                sky=lerp(sky,cloud,opacity);
                // Cloud-filtered scattering along the angular path to the sun.
                // Four texture taps approximate illumination through actual cloud gaps.
                // No fullscreen pass, depth texture, or render target.
                float3 q0=normalize(lerp(d,sun,.22));
                float3 q1=normalize(lerp(d,sun,.44));
                float3 q2=normalize(lerp(d,sun,.66));
                float3 q3=normalize(lerp(d,sun,.88));
                float c0=tex2D(_CloudNoise,CloudPlane(q0)*(_CloudScale*2.25)+drift).r;
                float c1=tex2D(_CloudNoise,CloudPlane(q1)*(_CloudScale*2.25)+drift).r;
                float c2=tex2D(_CloudNoise,CloudPlane(q2)*(_CloudScale*2.25)+drift).r;
                float c3=tex2D(_CloudNoise,CloudPlane(q3)*(_CloudScale*2.25)+drift).r;
                float cloudGap=1-(smoothstep(threshold,threshold+.18,c0)+smoothstep(threshold,threshold+.18,c1)+smoothstep(threshold,threshold+.18,c2)+smoothstep(threshold,threshold+.18,c3))*.25;
                float3 tangent=normalize(cross(float3(0,1,0),sun)+float3(.0001,0,0));
                float3 bitangent=cross(sun,tangent);
                float ang=atan2(dot(d,bitangent),dot(d,tangent));
                float band=smoothstep(.28,.88,.5+.26*sin(ang*11+1.4)+.18*sin(ang*19-.7));
                float rays=pow(sunDot,3.8)*(1-pow(sunDot,75))*visibleSun*smoothstep(.12,.38,y)*(1-opacity*.82)*(.17+.83*cloudGap)*lerp(.4,1,band);
                sky+=_SunColor.rgb*rays*_RayStrength;
                // One baked 3D volcanic relief, mapped to a fixed world bearing.
                // Bounded angular coordinates; no geometry at the far clipping plane.
                float2 direction=_VolcanoDirection.xz;
                if(_UseRelief>.5 && dot(direction,direction)>.01){
                  direction=normalize(direction);
                  float2 az=d.xz/max(length(d.xz),.0001);
                  float bearing=atan2(dot(az,float2(direction.y,-direction.x)),dot(az,direction));
                  float elevation=asin(clamp(y,-1.0,1.0));
                  float2 mv=float2(.5+bearing/(2*max(.08,_VolcanoWidth)),(elevation+.045)/(_VolcanoHeight+.045));
                  // A front-facing patch with transparent edges. Clamp keeps out-of-range UV finite.
                  float4 relief=tex2D(_VolcanoRelief,saturate(mv));
                  float inside=step(0,mv.x)*step(mv.x,1)*step(0,mv.y)*step(mv.y,1);
                  float foothill=smoothstep(-.042,.025,elevation);
                  float haze=lerp(.56,.20,smoothstep(-.01,.15,elevation));
                  float3 mountain=lerp(relief.rgb,_Horizon.rgb,haze);
                  sky=lerp(sky,mountain,relief.a*inside*foothill);
                }
                return half4(max(0,sky*_Exposure),1);
            }
            ENDCG
        }
    }
    Fallback Off
}
