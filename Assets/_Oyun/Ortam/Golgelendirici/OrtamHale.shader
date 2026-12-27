// Işık kaynağının etrafında sisin parlaması (hale): kameraya dönük kare, basamaklı yuvarlak.
// Sisten az etkilenir: uzaktaki lamba, haç ve tepe lambası sisin içinden parıltı olarak seçilir.
// Konum objenin merkezidir; köşeler gölgelendiricide kameraya çevrilir (mesh'in sınır kutusu bilerek büyük).
Shader "Oyun/Ortam Hale"
{
    Properties
    {
        _Renk ("Renk", Color) = (1, 0.74, 0.45, 1)
        _Guc ("Güç", Range(0, 4)) = 0.6
        _Boyut ("Yarıçap (m)", Float) = 1.2
        _Sertlik ("Merkeze toplanma", Range(0.5, 6)) = 2
        _SisDirenci ("Sise direnç", Range(0, 1)) = 0.6
        _YakinBas ("Yakında görünmez (m)", Float) = 1.5
        _YakinBoy ("Belirme boyu (m)", Float) = 3
        _Yonlu ("Yalnız yüzeyin baktığı yönden görünür (objenin +z'si)", Range(0, 1)) = 0
        _Yuzeyde ("Kameraya dönmez, yüzeyin üstünde yatar (objenin xy düzlemi)", Range(0, 1)) = 0
        _EnOrani ("En / boy", Float) = 1
        _UzakOran ("Uzakta büyüme: yarıçap en az uzaklık x bu (0 = kapalı)", Float) = 0
        _EnBuyuk ("Büyümenin sınırı (m)", Float) = 1.2
        _Kademe ("Renk basamağı (0 = yumuşak)", Float) = 8
        _NabizPayi ("Eşya nabzına uyma (0 = sabit)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" "IsikAlmaz" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Hale"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OrtamOrtak.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Renk;
                half _Guc, _Sertlik, _SisDirenci;
                float _Boyut, _YakinBas, _YakinBoy, _Yonlu, _Yuzeyde, _EnOrani, _UzakOran, _EnBuyuk, _Kademe;
                half _NabizPayi;
            CBUFFER_END
            half _OrtamEsyaNabiz;

            struct Giris { float4 konum : POSITION; float2 uv : TEXCOORD0; };
            struct Ara { float4 ekran : SV_POSITION; float2 uv : TEXCOORD0; float sis : TEXCOORD1; float yakin : TEXCOORD2; };

            Ara vert(Giris g)
            {
                Ara a;
                float3 merkez = TransformObjectToWorld(float3(0, 0, 0));
                float3 sag = UNITY_MATRIX_V[0].xyz;
                float3 yukari = UNITY_MATRIX_V[1].xyz;
                float2 k = g.uv * 2.0 - 1.0;
                float3 kameraya = normalize(_WorldSpaceCameraPos - merkez);
                // Yüzeyde yatan hale (kadran, geniş tabela): köşeden bakınca yüzeyle birlikte daralır, yüzeyden taşmaz
                float3 yuz = normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                sag = lerp(sag, normalize(TransformObjectToWorldDir(float3(1, 0, 0))), _Yuzeyde);
                yukari = lerp(yukari, normalize(TransformObjectToWorldDir(float3(0, 1, 0))), _Yuzeyde);
                float3 one = lerp(kameraya * 0.4, yuz * -0.15, _Yuzeyde);
                float boyut = max(_Boyut, min(distance(merkez, _WorldSpaceCameraPos) * _UzakOran, _EnBuyuk));
                float3 dunya = merkez + one + (sag * (k.x * _EnOrani) + yukari * k.y) * boyut;
                a.ekran = TransformWorldToHClip(dunya);
                a.uv = g.uv;
                a.sis = ComputeFogFactor(a.ekran.z);
                a.yakin = OrtamYakinSolma(merkez, _YakinBas, _YakinBoy);
                // Yönlü hale (tabela, kadran): yüzeye yandan ya da arkadan bakınca söner
                a.yakin *= lerp(1.0, smoothstep(0.05, 0.55, dot(yuz, kameraya)), _Yonlu);
                return a;
            }

            half4 frag(Ara a) : SV_Target
            {
                float d = length(a.uv * 2.0 - 1.0);
                float p = pow(saturate(1.0 - d), _Sertlik);
                p = _Kademe > 0.5 ? OrtamKademe(p, _Kademe) : p;
                half3 renk = _Renk.rgb * _Guc * p * a.yakin * lerp(1.0h, _OrtamEsyaNabiz, _NabizPayi);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    renk *= lerp(ComputeFogIntensity(a.sis), 1.0h, _SisDirenci);
                #endif
                return half4(renk, 1);
            }
            ENDHLSL
        }
    }
}
