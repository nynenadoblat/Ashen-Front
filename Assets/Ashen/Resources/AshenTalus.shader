Shader "Ashen/Talus"
{
    Properties
    {
        [NoScaleOffset] _Grain ("Clinker", 2D) = "gray" {}
        [HideInInspector] _Biome ("Valley biome", Float) = 0
        [HideInInspector] _CityBounds ("City perimeter", Vector) = (-19,-19,19,19)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Valley"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                float _Biome;
                float4 _CityBounds;
            CBUFFER_END

            struct Surface
            {
                float3 p : POSITION;
                half3 n : NORMAL;
                half4 tint : COLOR;
            };
            struct View
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 n : TEXCOORD1;
                half fog : TEXCOORD2;
                half4 tint : COLOR;
            };

            View Vert(Surface v)
            {
                View o;
                o.world = TransformObjectToWorld(v.p);
                o.clipPos = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(v.n);
                o.fog = ComputeFogFactor(o.clipPos.z);
                o.tint = v.tint;
                return o;
            }

            // Anti-aliased masks in world metres. Grid seams and guide marks
            // fade out below pixel scale rather than flickering at overview.
            float inside(float distanceToEdge, float aa)
            {
                return saturate(.5 - distanceToEdge / aa);
            }

            // The harbour surface is one flat quad in the perimeter mesh. The two
            // independently scrolling ripples follow the prevailing wind across it.
            half3 Harbour(float2 pos)
            {
                float t = _Time.y;
                float2 along = float2(dot(pos, float2(.866, .5)), dot(pos, float2(-.5, .866)));
                float2 drift = along * float2(.074, .48) + float2(t * .027, -t * .063);
                half3 swell = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, drift).rgb;
                half3 ripple = SAMPLE_TEXTURE2D(_Grain, sampler_Grain,
                    along * float2(.13, 1.18) + float2(t * -.039, t * .15) + swell.r * .13).rgb;
                float south = _CityBounds.y - pos.y;
                float causeway = max(abs(pos.x - 2) - 3.48, south - 16.2);
                float pier = max(abs(pos.x + 5.75) - 3.75, abs(south - 6.1) - 3.0);
                float quay = min(south - 3.25, min(causeway, pier));
                float coast = min(_CityBounds.z - 4 - pos.x, pos.x - _CityBounds.x + 2);
                float edge = min(quay, coast);
                half shallows = 1 - smoothstep(.2, 8, edge + swell.g * 1.15);
                half3 water = lerp(half3(.064,.216,.29), half3(.128,.474,.504), shallows);
                water *= .85 + .13 * swell.g + .16 * ripple.r;
                half glint = smoothstep(.575, .735, .42 * swell.r + .58 * ripple.r);
                half foam = (1 - smoothstep(.1, .68, abs(edge - swell.g * .6))) * ripple.b;
                water += half3(.47,.74,.74) * (.39 * glint + .48 * foam);
                water *= .5 + .5 * smoothstep(0, 1.2, quay);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    water = SRGBToLinear(saturate(water));
                #endif
                return water;
            }

            half4 Frag(View i) : SV_Target
            {
                float3 p = i.world;
                bool city = _Biome >= 4;
                float biome = city ? _Biome - 4 : _Biome;
                if (city && i.tint.r < .01 && i.tint.b > .99)
                    return half4(MixFog(Harbour(p.xz), i.fog), 1);
                float2 uv = p.xz + p.y * float2(.47, .71);
                half3 gravel = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, uv * .123).rgb;
                half3 grain = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, uv * .61 + float2(.71,.32)).rgb;
                half3 normal = normalize(i.n);
                half3 tint = i.tint.rgb;
                half cliff = saturate((.95 - normal.y) * 1.7);
                half layer = frac(p.y * 1.32 + gravel.g * .32 - p.z * .072);
                tint *= 1 + cliff * (smoothstep(.76, .97, layer) * .19 - .08);
                tint *= 1.0 + .31 * (gravel.r - .5) + .32 * (grain.r - .5) - .055 * gravel.b;

                // Split basalt pavers, a worn transport strip and oxidised
                // inlaid brass. Alpha 0 is reserved for intact metal and scree.
                float2 q = abs(p.xz);
                float pixel = max(.022, length(fwidth(p.xz)));
                float visible = saturate(1.15 - pixel * 2.8);
                float2 grid = abs(frac(p.xz / 3.5 + .5) - .5) * 3.5;
                float joint = inside(min(grid.x, grid.y) - .031, pixel);
                float rivet = inside(length(grid - .19) - .044, pixel);
                float trim = (gravel.r - .5) * .85;
                float drive = inside(q.x - 3.9 + trim, .25 + pixel);
                float aprons = inside(max(q.x - 12.45, abs(q.y - 38.5) - 10.35) + trim, pixel + .13);
                float yard = max(aprons, drive * inside(q.y - 48, pixel + .2)) * i.tint.a;
                float wear = saturate(1.14 - .7 * abs(gravel.g - .5) - .6 * gravel.b);
                float rut = inside(abs(q.x - 2.35) - .25, pixel + .23);
                // Reuse the two mipmapped relief samples. The biome is constant
                // for the entire draw. Metallic props have zero vertex alpha.
                half3 road = half3(.411, .38, .352);
                half3 distanceTint = half3(.607, .467, .401);
                half heat = 0;
                if (biome == 1)
                {
                    road = half3(.356, .403, .452);
                    distanceTint = half3(.573, .674, .752);
                    half frost = smoothstep(.52, .94, normal.y) * smoothstep(.21, .69, gravel.g);
                    frost *= saturate(.26 + p.y * .27) * i.tint.a;
                    tint = lerp(tint, half3(.79, .874, .91), frost * .85);
                }
                else if (biome == 2)
                {
                    road = half3(.36, .368, .308);
                    distanceTint = half3(.642, .596, .398);
                    half patina = smoothstep(.61, .78, gravel.g) * smoothstep(.46, .71, grain.r);
                    tint = lerp(tint, half3(.22, .472, .426), patina * i.tint.a * .85);
                }
                else if (biome == 3)
                {
                    road = half3(.36, .327, .359);
                    distanceTint = half3(.56, .36, .345);
                    // Confine embers to the outer cliff faces, away from units
                    // and craters. Widen and attenuate fine lines at a distance.
                    half fault = abs(gravel.g - .5 + .18 * (gravel.r - .5));
                    half width = .036 + min(pixel, .2) * .19;
                    heat = (1 - smoothstep(.005, width, fault)) * (.036 / width);
                    heat *= smoothstep(.32, .62, gravel.r) * cliff * i.tint.a * smoothstep(.3, .85, p.y);
                }
                if (city)
                {
                    // Packed ground takes its palette from the surrounding region.
                    float2 edge = max(_CityBounds.xy - p.xz, p.xz - _CityBounds.zw);
                    float wall = max(edge.x, edge.y);
                    float tunnel = max(abs(p.x - 2) - 2.2, abs(p.z - _CityBounds.y + 7.5) - 7.5);
                    float apron = min(wall, tunnel);
                    yard = (1 - smoothstep(.35, 1.55, apron + trim)) * i.tint.a;
                    float gate = inside(max(abs(p.x - 2) - 2.25, p.z - _CityBounds.y - 2.4), pixel);
                    half dust = .32 * (gravel.r - .5) + .19 * (grain.r - .5);
                    half grit = smoothstep(.66, .80, gravel.r);
                    half3 soil = biome == 1 ? half3(.49,.58,.655) :
                                 biome == 2 ? half3(.506,.454,.288) :
                                 biome == 3 ? half3(.39,.31,.337) : half3(.492,.358,.267);
                    road = soil + half3(.76,.66,.56)*dust;
                    road += half3(.26,.23,.18)*grit - .033*grain.b;
                    road *= 1 - .34 * smoothstep(-2.1, .25, wall + trim) * (1 - gate);
                    rut = gate * inside(abs(abs(p.x - 2) - .72) - .16, pixel + .19);
                    joint = 0;
                    rivet = 0;
                    aprons = 0;
                    wear = 1;
                }
                half3 concrete = road * (.85 + .25 * grain.r + .16 * (gravel.r - .5));
                concrete *= 1 + .051 * aprons - .088 * rut - .29 * visible * joint + .31 * visible * rivet;
                tint = lerp(tint, concrete, yard * lerp(.58, .96, wear));
                float end = inside(q.y - 28, pixel) * inside(5.2 - q.y, pixel);
                float rail = inside(abs(q.x - 3.46) - .055, pixel);
                float dash = inside(q.x - .058, pixel) * inside(frac(q.y * .33) - .57, pixel * .33);
                float warning = inside(abs(q.x - 3.14) - .21, pixel) *
                                inside(frac(q.y * 1.18 + q.x * .81) - .44, pixel);
                float rim = inside(abs(q.y - 28.5) - .29, pixel) *
                            inside(frac(q.x * .83 - q.y) - .46, pixel);
                half markings = saturate((rail + dash + warning * inside(24 - q.y, pixel)) * end + rim);
                if (city) markings = 0;
                tint = lerp(tint, half3(.85, .59, .29), markings * visible * saturate(wear * 1.6 - .52) * yard);

                // Darken fresh excavation by actual depth instead of stamping
                // road markings across the middle of a newly opened crater.
                float bowl = smoothstep(.08, .39, -p.y) * i.tint.a *
                             inside(max(q.x - 13, q.y - 29), pixel);
                tint = lerp(tint, i.tint.rgb * (.64 + .34 * gravel.r), bowl);
                float haze = saturate(max(q.x - 30, q.y - 60) * .009);
                tint = lerp(tint, distanceTint, haze * .68);

                #if !defined(UNITY_COLORSPACE_GAMMA)
                    tint = SRGBToLinear(saturate(tint));
                #endif
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                half direct = saturate(dot(normal, sun.direction)) * sun.shadowAttenuation;
                half3 ambient = lerp(half3(.265, .265, .333), half3(.51, .51, .545), saturate(normal.y));
                half3 shade = ambient + direct * min(sun.color, half3(1.42,1.42,1.42)) * .54;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    shade = sqrt(shade);
                #endif
                return half4(MixFog(tint * shade + heat * half3(.38, .033, .009), i.fog), 1);
            }
            ENDHLSL
        }
    }
}
