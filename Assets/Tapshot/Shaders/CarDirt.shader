// Car paint with a layer of dirt on top.
// Vertex colour alpha = how much dirt is left (1 dirty, 0 clean). Vertex colour red = how wet the surface is.
Shader "Tapshot/CarDirt"
{
    Properties
    {
        _BaseColor ("Paint Colour", Color) = (0.8, 0.1, 0.08, 1)
        _DirtMap ("Dirt Texture", 2D) = "white" {}
        _DirtScale ("Dirt Tiling (per metre)", Float) = 0.6
        _NoiseScale ("Dissolve Patch Size", Float) = 9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            // "ForwardOnly" so it also draws when a quality level uses deferred rendering (e.g. Mobile Low / web).
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DirtMap);
            SAMPLER(sampler_DirtMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _DirtMap_ST;
                float _DirtScale;
                float _NoiseScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 color : COLOR;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i + float3(0, 0, 0)), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float dirtLeft = i.color.a;
                float wet = i.color.r;

                // Noisy threshold so the mud breaks up into patches while it washes away.
                float noise = Noise(i.positionWS * _NoiseScale) * 0.7 + Noise(i.positionWS * _NoiseScale * 3.1) * 0.3;
                float dirt = smoothstep(0.0, 0.2, dirtLeft * 1.2 - noise);

                float3 mud = SAMPLE_TEXTURE2D(_DirtMap, sampler_DirtMap, i.uv * _DirtScale).rgb;
                float3 albedo = lerp(_BaseColor.rgb, mud, dirt);
                albedo *= lerp(1.0, 0.82, wet * dirt);   // wet mud is darker

                float3 n = normalize(i.normalWS);
                Light light = GetMainLight();
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 h = normalize(light.direction + v);

                float3 diffuse = albedo * (SampleSH(n) + light.color * saturate(dot(n, light.direction)));
                float gloss = lerp(0.55, 0.03, dirt) + wet * 0.5;
                float3 spec = light.color * pow(saturate(dot(n, h)), 70.0) * gloss;
                float rim = pow(1.0 - saturate(dot(n, v)), 4.0) * (1.0 - dirt) * 0.25;

                return half4(diffuse + spec + rim, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
