// The title: an invented island as a painted plaster relief, the sea round it and clouds that drift over it (LOOK.isle in game/look-street.js).
// All sums are done with z running towards you, as on the web page.
Shader "Road/Isle"
{
    Properties { [NoScaleOffset] _Map ("Island", 2D) = "black" {} _Puff ("Clouds", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } Blend SrcAlpha OneMinusSrcAlpha ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Art.hlsl"
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
            float _Puff;
            CBUFFER_END
            float4 _Pin[20], _Way[28], _IsleBox; float _Zoom;
            struct V { float4 cs:SV_POSITION; float3 p:TEXCOORD0; };
            V vert(float4 p:POSITION){ V o; float3 w=TransformObjectToWorld(p.xyz); o.cs=TransformWorldToHClip(w); o.p=float3(w.x,w.y,-w.z); return o; }
            float3 map(float2 m){ return SAMPLE_TEXTURE2D(_Map,sampler_Map,float2(m.x,1.-m.y)).rgb; }
            float hgt(float2 m){ float h=map(m).r; return h*h; }
            float sg2(float2 p,float2 a,float2 b,out float k){ float2 g=p-a,h=b-a; k=saturate(dot(g,h)/dot(h,h)); return length(g-h*k); }
            float3 isle(float h, float coast, float lit, float3 n, float3 p, float way)
            {
                float d=saturate(dot(n,normalize(float3(-.62,.62,-.35)))*.9+.1), st=noise(p.xz*float2(5.,1.3))*.5+noise(p.xz*float2(1.7,7.))*.5; float3 c=lerp(float3(.50,.47,.30),float3(.25,.31,.19),smoothstep(.01,.07,h+st*.03)); c=lerp(c,float3(.33,.27,.20),smoothstep(.18,.42,h+st*.08)); c=lerp(c,float3(.72,.68,.60),smoothstep(.55,.8,h+st*.1)); c=lerp(c,float3(.62,.50,.40),smoothstep(.10,.5,lit)*.9); c*=.86+.28*st;
                c*=float3(.40,.42,.46)+float3(1.16,1.,.76)*d; float dp=max(-coast,0.); float3 s=lerp(float3(.30,.44,.42),float3(.13,.24,.27),smoothstep(0.,.8,dp+st*.12)); s*=.86+.3*noise(p.xz*float2(.7,4.)+_Time.y*.05); s=lerp(s,float3(.78,.76,.66),smoothstep(.05,.0,abs(dp-.07-.05*st-.02*sin(_Time.y*.8)))*.55);
                c=lerp(float3(.66,.58,.42)*(.6+.6*d),c,smoothstep(.0,.09,coast)); c=lerp(s,c,smoothstep(-.02,.02,coast)); return lerp(c,float3(.86,.82,.70),way*.9);
            }
            float4 frag(V i):SV_Target
            {
                float3 p=i.p; float2 uv=i.cs.xy/_ScaledScreenParams.xy;
                if(_Puff>.5)
                {
                    float k=fbm(p.xz*.12+float2(_Time.y*.015,-_Time.y*.006))+.3*noise(p.xz*1.1+_Time.y*.02)-.17, a=smoothstep(.60,.72,k)*.86; float3 w=float3(.90,.88,.82)*(.82+.2*noise(p.xz*3.));
                    for(int j=0;j<20;j++) if(_Pin[j].z>1.5) a*=smoothstep(1.6,3.4,length(p.xz-_Pin[j].xy+float2(0.,-1.9))); clip(a-.004); return float4(Grade(w,uv),a);
                }
                float2 v=(p.xz-_IsleBox.xy)/_IsleBox.zw, m=clamp(v,.002,.998), e=1.2/float2(300.,380.); float3 t=map(m)*smoothstep(0.,.03,min(min(v.x,1.-v.x),min(v.y,1.-v.y)));
                float2 s=float2(hgt(m-float2(e.x,0.))-hgt(m+float2(e.x,0.)),hgt(m-float2(0.,e.y))-hgt(m+float2(0.,e.y)))*(2.6/(2.4*36./380.)); float3 n=normalize(float3(s.x,1.,s.y)); float px=fwidth(p.x)+fwidth(p.z), way=0., along=0., k;
                for(int j=0;j<27;j++){ float d=sg2(p.xz,_Way[j].xy,_Way[j+1].xy,k), L=length(_Way[j+1].xy-_Way[j].xy), w=max(.075,px*.55); way=max(way,smoothstep(w+px*.5,w-px*.5,d)*step(.42,frac((along+k*L)*1.35-_Time.y*.35))); along+=L; }
                float3 c=isle(t.r*t.r,(t.g*255.-128.)/127.,t.b,n,p,way);
                // the stops: white, yellow when you have been there; the one you are looking at is larger and rings
                for(int q=0;q<20;q++)
                {
                    float d=length(p.xz-_Pin[q].xy), on=_Pin[q].z, r=(on>1.5?.52:.30)*lerp(1.,.35,_Zoom); float3 pc=on>.5?float3(1.,.62,.03):float3(.95,.93,.86); c=lerp(c,float3(.05,.045,.04),smoothstep(r*1.3+px,r*1.3,d)); c=lerp(c,pc,smoothstep(r+px,r,d));
                    if(on>1.5){ float f=frac(_Time.y*.7); c=lerp(c,float3(1.,.8,.2),smoothstep(.09+px,.05,abs(d-.6-f*1.7))*(1.-f)); }
                }
                return float4(Grade(c,uv),1.);
            }
            ENDHLSL
        }
    }
}
