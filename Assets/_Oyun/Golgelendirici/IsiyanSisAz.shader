// Kendi ışığıyla parlayan ve sisten az etkilenen yüzey: hastanenin kırmızı haçı, saat kulesinin kadranı.
// Sahnenin sisi 75 m'de tam kapanır; bu yüzey sisin içinden de seçilir ve hedef oku yerine geçer.
Shader "Oyun/Isiyan Sis Az"
{
    Properties
    {
        [MainTexture] _BaseMap ("Doku", 2D) = "white" {}
        [MainColor] _BaseColor ("Renk", Color) = (0.9, 0.08, 0.06, 1)
        _Siddet ("Parlaklık", Range(0, 8)) = 3
        _SisDirenci ("Sise direnç (0 = normal sis, 1 = hiç sis yok)", Range(0, 1)) = 0.8
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Isiyan"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Siddet;
                half _SisDirenci;
            CBUFFER_END

            struct Giris { float4 konum : POSITION; float2 uv : TEXCOORD0; };
            struct Ara { float4 ekran : SV_POSITION; float2 uv : TEXCOORD0; float sis : TEXCOORD1; };

            Ara vert(Giris g)
            {
                Ara a;
                a.ekran = TransformObjectToHClip(g.konum.xyz);
                a.uv = TRANSFORM_TEX(g.uv, _BaseMap);
                a.sis = ComputeFogFactor(a.ekran.z);
                return a;
            }

            half4 frag(Ara a) : SV_Target
            {
                half3 renk = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, a.uv).rgb * _BaseColor.rgb * _Siddet;
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    // Normal sis yoğunluğunu "sis yok"a doğru çek
                    half gorunurluk = lerp(ComputeFogIntensity(a.sis), 1.0h, _SisDirenci);
                    renk = lerp(unity_FogColor.rgb, renk, gorunurluk);
                #endif
                return half4(renk, 1);
            }
            ENDHLSL
        }

        // Derinlik geçişi (URP derinlik dokusu isterse)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 konum : POSITION) : SV_POSITION { return TransformObjectToHClip(konum.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
