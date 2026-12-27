// The street-corner look (game/look-street.js) for Unity: a hand-made model of an old street on a hazy afternoon.
// Tiles, tin, bricks and asphalt are worked out per pixel, so the models only carry a colour and a material code.
#ifndef ROAD_ART_INCLUDED
#define ROAD_ART_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _Ball; // the street lies on a small ball that rolls along with the camera: x, z of its top, its radius
float _Hy, _Focus; // where the sky begins on the screen (0 bottom, 1 top); how far away the picture is sharp

float _Grow, _Fog; float4 _Hero; // landing in the street: it pops up ring by ring around you (99: it stands); how much haze

float h21(float2 p){ p=frac(p*float2(123.34,456.21)); p+=dot(p,p+45.32); return frac(p.x*p.y); }
float noise(float2 p){ float2 i=floor(p), f=frac(p); f=f*f*(3.-2.*f); return lerp(lerp(h21(i),h21(i+float2(1,0)),f.x),lerp(h21(i+float2(0,1)),h21(i+float2(1,1)),f.x),f.y); }
float fbm(float2 p){ return noise(p)*.55+noise(p*2.1+7.)*.3+noise(p*4.3+3.)*.15; }
float odd(float x){ return x-2.*floor(x*.5); }

float Rise(float3 p){ float g=saturate(_Grow-length(p.xz-_Hero.xz)*.085); return g>=1.?1.:1.-exp2(-9.*g)*cos(g*9.); }
// only for drawing: shadows and the game itself stay flat. Board.Wrap does the same sum
float3 Bend(float3 p){ p.y*=Rise(p); float2 q=p.xz-_Ball.xy; float d=max(length(q),1e-4), a=min(d/_Ball.z,3.1), r=_Ball.z+p.y; q/=d; return float3(_Ball.x+q.x*r*sin(a), r*cos(a)-_Ball.z, _Ball.y+q.y*r*sin(a)); }
float3 Mist(float3 c, float3 p){ return lerp(c,float3(.77,.79,.79),smoothstep(.42,1.25,length(p.xz-_Ball.xy)/_Ball.z)*.72*_Fog); }
float ridge(float x, float s){ return .030+.055*noise(float2(x*2.2+s,s))+.022*noise(float2(x*7.+s,s*3.)); }

// the camera: exposure, film curve, a little more colour, darker corners
float3 Grade(float3 c, float2 uv){
  c*=1.62; c=c*(1.+c*.14)/(1.+c*.62); float3 q=saturate(c); c=lerp(c,q*q*(3.-2.*q),.42); float l=dot(c,float3(.3,.59,.11)); c=max(0.,lerp(l.xxx,c,1.03));
  c=lerp(c,c*float3(1.035,1.,.95),.7)+float3(.006,.007,.009); float2 d=uv-.5; return saturate(c*(1.-dot(d,d)*.5)); }
#endif
