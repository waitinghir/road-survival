Shader "Road/Street"
{
    Properties
    {
        [NoScaleOffset] _Paper ("Lettering", 2D) = "white" {}
        _Local ("Texture moves with the object", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Dst", Float) = 0
        _Push ("Towards the camera", Float) = 0
        _ZW ("Depth", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2 // Off for people and cars: thin things like the hood are seen from inside too
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Art.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Local, _Src, _Dst, _Push, _ZW, _Cull;
        CBUFFER_END
        struct A { float4 p:POSITION; float3 n:NORMAL; float4 c:COLOR; float3 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull] Blend [_Src] [_Dst] ZWrite [_ZW] Offset [_Push], [_Push]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ _GROUND _PRINT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Paper); SAMPLER(sampler_Paper);
            struct V { float4 cs:SV_POSITION; float3 c:TEXCOORD0; float3 uv:TEXCOORD1; float3 ws:TEXCOORD2; float3 p:TEXCOORD3; float3 n:TEXCOORD4; float3 no:TEXCOORD5; float3 eye:TEXCOORD6; };
            V vert(A i)
            {
                V o; o.ws=TransformObjectToWorld(i.p.xyz); if(i.uv.z>-3.5&&i.uv.z<-2.5) o.ws+=float3(.022,.008,.012)*sin(_Time.y*2.1+o.ws.z*4.+o.ws.y*3.)*(.6+.4*sin(_Time.y*.7+o.ws.z)); float3 b=Bend(o.ws); o.cs=TransformWorldToHClip(b); o.eye=_WorldSpaceCameraPos-b;
                o.n=TransformObjectToWorldNormal(i.n); o.p=lerp(o.ws,i.p.xyz,_Local); o.no=normalize(lerp(o.n,i.n,_Local)); o.c=SRGBToLinear(i.c.rgb); o.uv=i.uv; return o;
            }
            float3 bump(float3 p, float3 n, float s, float a){ float3 d=float3(noise(p.yz*s+3.)-noise(p.yz*s+3.35),noise(p.zx*s)-noise(p.zx*s+.35),noise(p.xy*s+7.)-noise(p.xy*s+7.35)); return normalize(n+d*a); }
            float3 light(float3 c, float3 n, float3 v, float sh, float gloss)
            {
                float3 sun=_MainLightPosition.xyz; float w=saturate(dot(n,sun)*.86+.14), up=n.y*.5+.5; float3 l=lerp(float3(.215,.21,.215),float3(.37,.42,.475),up)+float3(1.14,1.02,.83)*w*sh;
                float3 h=normalize(sun+v); float3 o=c*l+float3(1.,.93,.8)*pow(max(dot(n,h),0.),lerp(14.,70.,gloss))*lerp(.05,.55,gloss)*sh; float f=pow(1.-max(dot(n,v),0.),4.); return o+float3(.62,.66,.66)*f*lerp(.05,.35,gloss);
            }
            float3 doll(float3 c, float3 n, float3 v, float sh, float gloss)
            {
                float3 sun=_MainLightPosition.xyz; float d=dot(n,sun), w=smoothstep(-.55,1.,d), up=n.y*.5+.5; sh=lerp(.45,1.,sh); float y=dot(c,float3(.3,.59,.11)); c=lerp(c,y*float3(1.12,1.,.92),.08);
                float3 l=lerp(float3(.37,.31,.29),float3(.45,.45,.47),up)+float3(.96,.85,.73)*w*sh; float3 deep=c*c*float3(.46,.2,.14)*(1.-abs(d))*sh; // warm where light turns into shade
                float3 h=normalize(sun+v); float f=pow(1.-max(dot(n,v),0.),3.); return c*l+deep+float3(1.,.95,.85)*(pow(max(dot(n,h),0.),lerp(9.,70.,gloss))*lerp(.07,.6,gloss)*sh+f*lerp(.10,.3,gloss)*up);
            }
            // tile, tin, cloth, shutter, plaster, steel, paint, wood; 0 is clay with thumb marks in it
            float3 solid(float3 c, float e, float3 n, float3 nw, float3 p, float3 v, float sh)
            {
                int m=(int)floor(max(-e,0.)+.5); float u=abs(n.x)>abs(n.z)?p.z:p.x, px=length(fwidth(p)), flat_=step(.6,abs(n.y)), g=0.; float3 b=nw; c*=.93+.14*fbm(p.xz*2.3+p.y*1.7);
                if(m==1&&flat_<.5){ float2 q=float2(u/.115,p.y/.058); q.x+=.5*odd(floor(q.y)); float2 f=abs(frac(q)-.5); float k=smoothstep(.40,.47,max(f.x,f.y*.92)), fade=smoothstep(.035,.012,px); c*=lerp(1.,.86+.24*h21(floor(q)),fade); c=lerp(c,c*.66+.05,k*fade*.8); g=.12; }
                else if(m==2){ float a=flat_>.5&&abs(n.x)<=.05?p.x:flat_>.5?p.z:u; float s=sin(a*70.), fade=smoothstep(.04,.012,px); b=normalize(nw+float3(0.,0.,cos(a*70.)*.55*fade)); c*=1.+.10*s*fade; float r=smoothstep(.50,.72,fbm(p.xz*1.7+p.y*2.)+.10*noise(float2(a*9.,p.y*1.5))); c=lerp(c,float3(.27,.125,.07),r*.75); }
                else if(m==3){ c*=.95+.08*noise(p.xy*40.+p.zz*40.); c=lerp(c,c*.72,smoothstep(.55,.8,fbm(p.xz*3.+p.y))*.6); }
                else if(m==4){ float s=frac(p.y/.062); c*=lerp(1.,.62+.45*smoothstep(0.,.35,s)*smoothstep(1.,.8,s),smoothstep(.03,.01,px)); c=lerp(c,float3(.27,.15,.09),smoothstep(.58,.75,fbm(float2(u*2.,p.y*3.)))*.45); }
                else if(m==6){ float r=noise(float2(dot(reflect(-v,nw),float3(3.1,2.3,1.7))*1.6,p.y*3.)); c*=.62+.7*r; g=.9; }
                else if(m==7){ g=.85; }
                else if(m==8){ c*=.82+.3*noise(float2(u*38.,p.y*2.5)); }
                if(m==0||m==3) b=bump(p,b,m==0?17.:9.,m==0?(_Local>.5?.13:.3):.26); else if(m==5) b=bump(p,b,9.,.26);
                if((m==5||m==1)&&flat_<.5){ float s=noise(float2(u*7.,p.y*.7))*noise(float2(u*19.,p.y*.4)+4.); c=lerp(c,c*float3(.55,.52,.47),smoothstep(.26,.6,s)*.85); c*=lerp(.74,1.,smoothstep(.0,.55,p.y)); }
                return (_Local>.5?doll(c,b,v,sh,g):light(c,b,v,sh,g))+c*max(e,0.)*1.2;
            }
            // asphalt with patches and old paint; brick pavement with moss; earth
            float3 ground(float3 c, float e, float3 n, float3 p, float3 v, float sh)
            {
                float px=length(fwidth(p.xz)), top=step(.6,n.y); float3 b=n;
                if(e>1.5) c*=.82+.34*fbm(p.xz*.8);
                else if(e>.8){ float paint=step(.5,c.g); float3 a=float3(.118,.125,.138)*(.86+.30*noise(p.xz*34.))*(.86+.3*fbm(p.xz*.9)); float2 s=p.xz*float2(.42,.31)+float2(.3,.7), q=floor(s), f=frac(s); float pt=step(.80,h21(q+5.))*step(.12,f.x)*step(f.x,.86)*step(.2,f.y)*step(f.y,.8); a*=1.-.24*pt;
                    float cr=abs(fbm(p.xz*1.3+2.)-.5); a*=1.-.5*smoothstep(.010,.002,cr)*smoothstep(.45,.6,noise(p.xz*.35)); a*=1.-.45*smoothstep(.66,.8,noise(p.xz*1.05+9.)); c=lerp(a,lerp(a,c*.9,smoothstep(.30,.55,fbm(p.xz*5.)+.13)),paint); b=bump(p,n,30.,.18); }
                else if(top>.5&&c.r>.30){ float2 q=p.xz/.245; q.x+=.5*odd(floor(q.y)); float2 f=abs(frac(q)-.5); float r=h21(floor(q)), k=smoothstep(.43,.485,max(f.x,f.y)); c*=.84+.28*r; c=lerp(c,c*float3(1.05,.85,.77),step(.80,h21(floor(q)+3.))); c=lerp(c,c*.62,k*smoothstep(.05,.02,px)); c*=.90+.2*fbm(p.xz*1.6); c=lerp(c,float3(.20,.22,.13),smoothstep(.62,.8,fbm(p.xz*2.2+4.))*k*.7); b=bump(p,n,11.,.12); }
                else c*=.85+.25*fbm(p.xz*5.+p.y*4.);
                return light(c,b,v,sh,0.);
            }
            float4 frag(V i, bool front:SV_IsFrontFace):SV_Target
            {
                if(!front){ i.n=-i.n; i.no=-i.no; }
                float3 n=normalize(i.n), v=normalize(i.eye); float sh=MainLightRealtimeShadow(TransformWorldToShadowCoord(i.ws)); float2 uv=GetNormalizedScreenSpaceUV(i.cs); float a=1.; float3 c;
            #if defined(_PRINT)
                float4 t=SAMPLE_TEXTURE2D(_Paper,sampler_Paper,i.uv.xy); clip(t.a-.05); a=t.a; c=solid(LinearToSRGB(t.rgb)*.92,0.,normalize(i.no),n,i.p,v,sh);
            #elif defined(_GROUND)
                c=ground(i.c,i.uv.z,n,i.ws,v,sh);
            #else
                c=solid(i.c,i.uv.z,normalize(i.no),n,i.p,v,sh);
            #endif
            #if defined(_SCREEN_SPACE_OCCLUSION)
                c*=lerp(_Local>.5?float3(.55,.47,.43):float3(.27,.25,.26),1.,SampleAmbientOcclusion(uv));
            #endif
                return float4(Grade(Mist(c,i.ws),uv),a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(A i):SV_POSITION { float3 w=TransformObjectToWorld(i.p.xyz); w.y*=Rise(w); return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w,TransformObjectToWorldNormal(i.n),_LightDirection))); }
            half4 frag():SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A i):SV_POSITION { return TransformWorldToHClip(Bend(TransformObjectToWorld(i.p.xyz))); }
            half4 frag(float4 p:SV_POSITION):SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
