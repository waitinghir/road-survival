// Everything painted on the ground for the player: 1 a car will be here next, 2 the step after, 3 you can step here, 4 pushing goes that way, 5 you, 6 the goal
Shader "Road/Marks"
{
    Properties { _Kind ("Kind", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Offset -4, -4
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Art.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Kind;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float2 q:TEXCOORD0; };
            V vert(float4 p:POSITION, float2 uv:TEXCOORD0){ V o; o.cs=TransformWorldToHClip(Bend(TransformObjectToWorld(p.xyz))); o.q=uv-.5; return o; }
            float bx(float2 q,float2 b,float r){ float2 d=abs(q)-b+r; return length(max(d,0.))+min(max(d.x,d.y),0.)-r; }
            float sg(float2 p,float2 a,float2 b){ float2 g=p-a,h=b-a; return length(g-h*saturate(dot(g,h)/dot(h,h))); }
            float chev(float2 q,float y){ q.x=abs(q.x); return sg(q,float2(0.,y+.12),float2(.19,y-.05)); }
            float4 frag(V i):SV_Target
            {
                int k=(int)(_Kind+.5); float2 q=i.q; float a=0.,w=.012; float3 c=float3(.584,.03,.012);
                if(k==1){ float d=bx(q,float2(.46,.5),.07); a=smoothstep(w,-w,d); float s=smoothstep(.45,.55,abs(frac(q.y*2.-_Time.y*1.6)-.5)*2.); c=lerp(c,float3(.76,.1,.045),s*.5+smoothstep(-.09,-.02,d)*.5); a*=.8+.12*s; }
                else if(k==2){ a=smoothstep(.05,.03,min(chev(q,.12),chev(q,-.16)))*.85; }
                else if(k==3){ a=smoothstep(.1,.08,length(q))*.8; c=float3(.96,.92,.79); }
                else if(k==4){ float d=min(sg(q,float2(0.,-.2),float2(0.,.17)),chev(q,.1)), b=bx(q,.44,.12); a=max(smoothstep(.065,.045,d),max(smoothstep(.03,.014,abs(b)),smoothstep(0.,-.02,b)*.22)); c=float3(.028,.19,.55); }
                else if(k==5){ float r=length(q), e=.40+.02*sin(_Time.y*4.); a=max(smoothstep(.05,.03,abs(r-e)),smoothstep(.45,.0,r)*.45); c=float3(1.,.54,.004); }
                else { float d=bx(q,.46,.1); a=smoothstep(w,-w,d)*.72; float f=frac(_Time.y*.6); c=lerp(float3(.05,.33,.125),1.,smoothstep(.04,.0,abs(max(abs(q.x),abs(q.y))-f*.46))*(1.-f)*.6); }
                clip(a-.004); return float4(Grade(c,i.cs.xy/_ScreenParams.xy),a);
            }
            ENDHLSL
        }
    }
}
