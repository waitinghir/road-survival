// The cloud you fall through between the island and the street. Covers the whole picture, not the buttons
Shader "Road/Veil"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+400" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Art.hlsl"
            float _Veil;
            float4 vert(float4 p:POSITION):SV_POSITION { return TransformObjectToHClip(p.xyz); }
            float4 frag(float4 cs:SV_POSITION):SV_Target
            {
                float2 uv=cs.xy/_ScaledScreenParams.xy; float n=fbm(uv*float2(2.6,4.2)+float2(_Time.y*.12,_Veil*.6)), s=noise(uv*float2(5.,9.)+_Time.y*.2);
                return float4(float3(.695,.658,.565)*(.95+.09*s),smoothstep(n*.8,n*.8+.28,_Veil*1.1));
            }
            ENDHLSL
        }
    }
}
