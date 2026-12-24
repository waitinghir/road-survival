Shader "Road/Sky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Art.hlsl"
            float4 vert(float4 p:POSITION):SV_POSITION { return TransformObjectToHClip(p.xyz); }
            float4 frag(float4 s:SV_POSITION):SV_Target
            {
                float2 q=s.xy/_ScreenParams.xy; if(_ProjectionParams.x<0.) q.y=1.-q.y; float st=noise(float2(q.x*5.,q.y*40.))*.5+noise(float2(q.x*13.,q.y*90.))*.5;
                float3 c=lerp(float3(.80,.81,.78),float3(.44,.57,.66),smoothstep(.72,1.05,q.y))*(.95+.09*st); c=lerp(c,float3(.87,.84,.77),smoothstep(.45,.75,fbm(float2(q.x*2.4+_Time.y*.006,q.y*8.)))*.55); return float4(Grade(c,q),1.);
            }
            ENDHLSL
        }
    }
}
