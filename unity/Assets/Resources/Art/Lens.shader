// What makes the street look like a small model: only what is near you is sharp, as when you photograph something tiny; and a little grain
Shader "Road/Lens"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" } ZWrite Off ZTest Always Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Art.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float eye(float2 q){ return LinearEyeDepth(SampleSceneDepth(q),_ZBufferParams); }
            float soft(float z){ return min(saturate((abs(z-_Focus)-4.5)/13.),.62); } // never so soft that you can't see the train go by
            float3 col(float2 q){ return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,q,0).rgb; }
            float4 frag(Varyings i):SV_Target
            {
                float2 q=i.texcoord; float z=eye(q), b=_Focus>0.?soft(z):0., asp=_ScreenParams.y/_ScreenParams.x; float3 c=col(q);
                if(b>.02){ float n=1., R=b*.0085, j=h21(floor(i.positionCS.xy)); for(int k=0;k<12;k++){ float a=k*2.4+j, r=R*sqrt((k+.5)/12.); float2 s=q+float2(cos(a)*asp,sin(a))*r; float zz=eye(s), w=zz<z-1.5?max(soft(zz),.05):1.; c+=col(s)*w; n+=w; } c/=n; }
                return float4(c*(.98+.04*h21(floor(i.positionCS.xy/3.)+floor(_Time.y*12.))),1.);
            }
            ENDHLSL
        }
    }
}
