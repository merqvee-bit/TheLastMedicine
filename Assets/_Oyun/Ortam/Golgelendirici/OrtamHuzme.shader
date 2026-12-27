// Lambanın altındaki ışık hüzmesi: içi boş, ucuz bir koni. Toplamalı (ekler), kenara doğru ve aşağı doğru söner,
// içinde hafif kıpırdayan toz. Sisle birlikte kaybolur. _Guc titreyen lambayla birlikte değişir (OrtamYonetici).
// Obje lambanın ışığındadır (koninin tepesi): _DipBoy açıksa oyuncu lambanın dibine geldikçe koni solar.
Shader "Oyun/Ortam Huzme"
{
    Properties
    {
        _Renk ("Renk", Color) = (1, 0.74, 0.45, 1)
        _Guc ("Güç", Range(0, 2)) = 0.22
        _YakinBas ("Yakında görünmez (m)", Float) = 0.8
        _YakinBoy ("Belirme boyu (m)", Float) = 3
        _DikeySonme ("Aşağı doğru sönme (büyük = yalnız lambanın altı)", Range(0.5, 5)) = 1.4
        _KenarSonme ("Kenara doğru sönme (büyük = ince, içi boş)", Range(1, 8)) = 3
        _Kademe ("Basamak", Range(3, 16)) = 6
        _DipBas ("Lambanın dibinde solma başlar (m, yatay)", Float) = 0
        _DipBoy ("Solmanın boyu (m; 0 = kapalı)", Float) = 0
        _DipEnAz ("Dipte kalan güç", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "IsikAlmaz" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Huzme"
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
                float _YakinBas, _YakinBoy, _DikeySonme, _KenarSonme, _Kademe, _DipBas, _DipBoy, _DipEnAz;
            CBUFFER_END

            struct Giris { float4 konum : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Ara { float4 ekran : SV_POSITION; float3 dunya : TEXCOORD0; float3 normal : TEXCOORD1; float3 uv : TEXCOORD2; float sis : TEXCOORD3; };

            Ara vert(Giris g)
            {
                Ara a;
                a.dunya = TransformObjectToWorld(g.konum.xyz);
                a.ekran = TransformWorldToHClip(a.dunya);
                a.normal = TransformObjectToWorldNormal(g.normal);
                // Oyuncu lambanın altına yaklaşınca koni ekranı kaplamasın (yatay uzaklığa göre)
                float3 tepe = TransformObjectToWorld(float3(0, 0, 0));
                float dip = _DipBoy > 0.001 ? lerp(_DipEnAz, 1.0, saturate((distance(tepe.xz, _WorldSpaceCameraPos.xz) - _DipBas) / _DipBoy)) : 1.0;
                a.uv = float3(g.uv, dip);
                a.sis = ComputeFogFactor(a.ekran.z);
                return a;
            }

            half4 frag(Ara a) : SV_Target
            {
                float3 bakis = normalize(_WorldSpaceCameraPos - a.dunya);
                float kenar = pow(saturate(abs(dot(normalize(a.normal), bakis))), _KenarSonme);
                float dikey = pow(saturate(a.uv.y), _DikeySonme);   // saturate: taban negatif olamaz (derleyici uyarısı)
                float toz = 0.75 + 0.25 * OrtamGurultu(a.dunya.xz * 3.0 + a.dunya.y * 2.0 + _Time.y * 0.4);
                half3 renk = _Renk.rgb * _Guc * a.uv.z * OrtamKademe(kenar * dikey * toz, _Kademe) * OrtamYakinSolma(a.dunya, _YakinBas, _YakinBoy);
                return half4(MixFogColor(renk, half3(0, 0, 0), a.sis), 1);
            }
            ENDHLSL
        }
    }
}
