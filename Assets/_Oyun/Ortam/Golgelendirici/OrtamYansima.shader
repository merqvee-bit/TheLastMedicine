// Islak asfalt hissi: lambanın altında, yerde yatan ve kenarları sönen ışık lekesi.
// Leke dünya koordinatında hesaplanır (yerde bir elips), bakana doğru uzar; su birikintilerinde daha parlaktır.
// Ekran açısıyla hesaplanmaz: öyle olunca ekranda dik duran bir kutu gibi okunuyordu.
// Obje lambanın tam altına, yere konur.
Shader "Oyun/Ortam Islak Yansima"
{
    Properties
    {
        _Renk ("Renk", Color) = (1, 0.7, 0.4, 1)
        _Guc ("Güç", Range(0, 3)) = 0.9
        _En ("Lekenin yarı eni (m)", Range(0.2, 2)) = 0.55
        _Boy ("Lekenin bakana doğru yarı boyu (m)", Range(0.2, 3)) = 1.3
        _SuOrani ("Su birikintisi oranı", Range(0, 1)) = 0.55
        _Yaricap ("Etki yarıçapı (m)", Float) = 3.5
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-30" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" "IsikAlmaz" = "True" }
        Blend One One
        ZWrite Off
        Offset -1, -1

        Pass
        {
            Name "Yansima"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OrtamOrtak.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Renk;
                half _Guc;
                float _En, _Boy, _SuOrani, _Yaricap;
            CBUFFER_END

            struct Giris { float4 konum : POSITION; };
            struct Ara { float4 ekran : SV_POSITION; float3 dunya : TEXCOORD0; float3 merkez : TEXCOORD1; float sis : TEXCOORD2; };

            Ara vert(Giris g)
            {
                Ara a;
                a.dunya = TransformObjectToWorld(g.konum.xyz);
                a.merkez = TransformObjectToWorld(float3(0, 0, 0));
                a.ekran = TransformWorldToHClip(a.dunya);
                a.sis = ComputeFogFactor(a.ekran.z);
                return a;
            }

            half4 frag(Ara a) : SV_Target
            {
                float2 p = a.dunya.xz - a.merkez.xz;
                float2 k = _WorldSpaceCameraPos.xz - a.merkez.xz;
                float uzak = length(k);
                float2 u = k / max(uzak, 0.001);
                float uzama = saturate(uzak / 4.0);            // lambanın dibinde yuvarlak, uzaklaştıkça bakana doğru uzar
                float boy = lerp(_En, _Boy, uzama);
                p -= u * (boy * 0.45 * uzama);
                float boyuna = dot(p, u) / boy, enine = dot(p, float2(-u.y, u.x)) / _En;
                float s = exp(-(boyuna * boyuna + enine * enine));

                // Düzensiz su birikintileri: dünya koordinatında gürültü; kuru yerde de hafif bir parıltı kalır
                float esik = 1.0 - _SuOrani;
                float su = lerp(0.15, 1.0, smoothstep(esik - 0.12, esik + 0.12, OrtamFbm(a.dunya.xz * 1.3 + 7.3)));
                float kenar = smoothstep(_Yaricap, _Yaricap * 0.7, length(a.dunya.xz - a.merkez.xz));
                half3 renk = _Renk.rgb * _Guc * OrtamKademe(s * su, 16.0) * kenar;   // çok basamak: dış kenar halka gibi durmaz, söner
                return half4(MixFogColor(renk, half3(0, 0, 0), a.sis), 1);
            }
            ENDHLSL
        }
    }
}
