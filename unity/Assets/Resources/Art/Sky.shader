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
            struct V { float4 cs:SV_POSITION; float4 at:TEXCOORD0; };
            V vert(float4 p:POSITION) { V o; o.cs=TransformObjectToHClip(p.xyz); o.at=ComputeScreenPos(o.cs); return o; }
            float4 frag(V i):SV_Target
            {
                float2 q=i.at.xy/i.at.w; float st=noise(float2(q.x*5.,q.y*40.))*.5+noise(float2(q.x*13.,q.y*90.))*.5;
                float z=q.y-_Hy; float3 c=lerp(float3(.83,.82,.77),float3(.44,.57,.66),smoothstep(-.02,.30,z))*(.95+.09*st); if(_Hy>1.05) c=float3(.20,.29,.31)*(.95+.09*st); c=lerp(c,float3(.87,.84,.77),smoothstep(.45,.75,fbm(float2(q.x*2.4+_Time.y*.006,q.y*8.)))*.55);
                if(_Hy>1.05) return float4(Grade(c,q),1.);
                c=lerp(c,float3(.60,.64,.61)*(.95+.1*st),step(z,ridge(q.x*1.5,2.)*2.3)); c=lerp(c,float3(.66,.67,.60)*(.95+.1*st),step(z,ridge(q.x*2.3,7.)*1.35)); return float4(Grade(c,q),1.);
            }
            ENDHLSL
        }
    }
}
