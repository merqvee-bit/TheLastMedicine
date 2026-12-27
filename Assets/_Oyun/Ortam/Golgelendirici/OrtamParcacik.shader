// Ortam parçacıkları: lamba altındaki toz (toplamalı) ve rüzgarda uçuşan kağıt/yaprak (alfa kesik, sıralama gerekmez).
Shader "Oyun/Ortam Parcacik"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Renk ("Renk", Color) = (1, 1, 1, 1)
        _Guc ("Güç", Range(0, 4)) = 1
        _Kes ("Alfa kesme (0 = kapalı)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _KaynakKarisim ("Kaynak karışım", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _HedefKarisim ("Hedef karışım", Float) = 1
        [Enum(Off, 0, On, 1)] _DerinlikYaz ("Derinlik yaz", Float) = 0
        _Isiklanma ("Ortam ışığı alma (yaprak)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "IsikAlmaz" = "True" }
        Blend [_KaynakKarisim] [_HedefKarisim]
        ZWrite [_DerinlikYaz]
        Cull Off

        Pass
        {
            Name "Parcacik"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Renk;
                half _Guc, _Kes, _Isiklanma;
            CBUFFER_END

            struct Giris { float4 konum : POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; };
            struct Ara { float4 ekran : SV_POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; float sis : TEXCOORD1; };

            Ara vert(Giris g)
            {
                Ara a;
                float3 dunya = TransformObjectToWorld(g.konum.xyz);
                a.ekran = TransformWorldToHClip(dunya);
                a.uv = TRANSFORM_TEX(g.uv, _MainTex);
                half4 r = g.renk * _Renk;
                // Yaprak ve kağıt: ay ve ortam ışığıyla kabaca aydınlanır (karanlıkta parlamasın)
                half3 isik = _MainLightColor.rgb * 0.35 + SampleSH(half3(0, 1, 0));
                r.rgb *= lerp(half3(1, 1, 1), isik, _Isiklanma);
                a.renk = r;
                a.sis = ComputeFogFactor(a.ekran.z);
                return a;
            }

            half4 frag(Ara a) : SV_Target
            {
                half4 d = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, a.uv) * a.renk;
                if (_Kes > 0) clip(d.a - _Kes);
                half3 renk = d.rgb * _Guc;
                if (_Kes > 0)
                    renk = MixFog(renk, a.sis);
                else
                {
                    // Toplamalı (One One) ve önceden çarpılmış saydam (One OneMinusSrcAlpha: duman) karışım:
                    // sisle birlikte renk de alfa da söner, uzaktaki duman siste koyu leke kalmaz
                    half sis = 1.0h;
                    #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                        sis = ComputeFogIntensity(a.sis);
                    #endif
                    d.a *= sis;
                    renk *= d.a;
                }
                return half4(renk, d.a);
            }
            ENDHLSL
        }
    }
}
