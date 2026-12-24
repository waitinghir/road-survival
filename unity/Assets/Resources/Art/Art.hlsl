// The street-corner look (game/look-street.js) for Unity: a hand-made model of an old street on a hazy afternoon.
// Tiles, tin, bricks and asphalt are worked out per pixel, so the models only carry a colour and a material code.
#ifndef ROAD_ART_INCLUDED
#define ROAD_ART_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float4 _Bend; // x: from this z on the ground curves away, y: how fast, z: where the mist starts, w: how long until it is thick

float h21(float2 p){ p=frac(p*float2(123.34,456.21)); p+=dot(p,p+45.32); return frac(p.x*p.y); }
float noise(float2 p){ float2 i=floor(p), f=frac(p); f=f*f*(3.-2.*f); return lerp(lerp(h21(i),h21(i+float2(1,0)),f.x),lerp(h21(i+float2(0,1)),h21(i+float2(1,1)),f.x),f.y); }
float fbm(float2 p){ return noise(p)*.55+noise(p*2.1+7.)*.3+noise(p*4.3+3.)*.15; }
float odd(float x){ return x-2.*floor(x*.5); }

// only for drawing: the street sinks behind the horizon. Shadows and the game itself stay flat
float3 Bend(float3 p){ float d=max(0.,p.z-_Bend.x); p.y-=d*d*_Bend.y; return p; }
float3 Mist(float3 c, float3 p){ return lerp(c,float3(.77,.79,.79),smoothstep(0.,1.,(p.z-_Bend.z)/max(_Bend.w,.01))*.8); }

// the camera: exposure, film curve, a little more colour, darker corners
float3 Grade(float3 c, float2 uv){
  c*=1.62; c=c*(1.+c*.14)/(1.+c*.62); c=lerp(c,c*c*(3.-2.*c),.42); float l=dot(c,float3(.3,.59,.11)); c=max(0.,lerp(l.xxx,c,1.16));
  c=lerp(c,c*float3(1.02,1.,.965),.7)+float3(.006,.007,.009); float2 d=uv-.5; return saturate(c*(1.-dot(d,d)*.42)); }
#endif
