// Behind the gift: rays of light that turn, brighter while the box is opening. Fills the whole picture
Shader "Road/Burst"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Art.hlsl"
            float4 _Burst; // how far the rays have turned, how much light (0..1), the middle of the rays from the bottom (0..1)
            struct V { float4 cs:SV_POSITION; float4 at:TEXCOORD0; };
            V vert(float4 p:POSITION) { V o; o.cs=TransformObjectToHClip(p.xyz); o.at=ComputeScreenPos(o.cs); return o; }
            float4 frag(V i):SV_Target
            {
                float2 q=i.at.xy/i.at.w; float2 d=(q-float2(.5,_Burst.z))*float2(_ScreenParams.x/_ScreenParams.y,1.); float r=length(d), a=atan2(d.y,d.x)/6.2831853*14.+_Burst.x;
                float w=2.23*fwidth(r)/max(r,1e-3), s=abs(frac(a)-.5), ray=smoothstep(.25-min(w,.2),.25+min(w,.2),s); if(w>.5) ray=.5; ray*=smoothstep(.02,.12,r);
                float3 c=lerp(float3(.075,.33,.31),float3(.13,.45,.41),ray); c*=.96+.08*noise(q*float2(60.,110.));
                float glow=exp(-r*r*lerp(26.,7.,_Burst.y)); c=lerp(c,float3(1.,.86,.5),glow*lerp(.25,.85,_Burst.y)); c+=ray*_Burst.y*float3(.30,.25,.12)*smoothstep(.75,.0,r);
                return float4(Grade(c,q),1.);
            }
            ENDHLSL
        }
    }
}
