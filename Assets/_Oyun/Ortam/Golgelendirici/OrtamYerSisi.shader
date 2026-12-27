// Yerde sürünen sis: oyuncuyu izleyen, yere yatay ızgara. Desen dünya koordinatında kayar (ızgara kaysa da sis kaymaz).
// Işıklar sisi köşe başına aydınlatır (PS1 usulü köşe ışığı). Kameranın dibinde ve iç mekanlarda görünmez.
// Işıkları URP'nin nesne başına listesinden (en çok 8) DEĞİL, OrtamYonetici'nin her kare yazdığı genel diziden okur:
// şehre kaç ışık eklenirse eklensin sis 8 ışık sınırına takılmaz ve hangi ışığın sayılacağı oyuncu yürürken değişmez.
Shader "Oyun/Ortam Yer Sisi"
{
    Properties
    {
        _Renk ("Renk (a = en çok saydamlık)", Color) = (0.36, 0.42, 0.48, 0.42)
        _Olcek ("Desen ölçeği", Range(0.01, 1)) = 0.09
        _Kayma ("Kayma (m/sn)", Vector) = (0.35, 0.12, 0, 0)
        _IsikEtkisi ("Işıkların etkisi", Range(0, 1)) = 0.05
        _YakinBas ("Yakında görünmez (m)", Float) = 2.5
        _YakinBoy ("Belirme boyu (m)", Float) = 4
        _Kademe ("Basamak", Range(2, 12)) = 4
        _Titrek ("Basamak kenarını dağıt (0 = sert çizgi)", Range(0, 1)) = 0
        _Tohum ("Katman tohumu", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "IsikAlmaz" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "YerSisi"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OrtamOrtak.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Renk;
                float4 _Kayma;
                float _Olcek, _IsikEtkisi, _YakinBas, _YakinBoy, _Kademe, _Titrek, _Tohum;
            CBUFFER_END

            // OrtamYonetici'nin her kare verdiği değerler: iki iç mekanın ve en yakın girilen evin xz dikdörtgeni, bölgenin sis çarpanı
            float4 _OrtamIc0, _OrtamIc1, _OrtamIc2;
            float _OrtamYerSisiCarpan;

            struct Giris { float4 konum : POSITION; half4 renk : COLOR; };
            struct Ara
            {
                float4 ekran : SV_POSITION;
                float3 dunya : TEXCOORD0;
                half4 isik : TEXCOORD1;   // rgb = ışık, a = kenar solması
                float sis : TEXCOORD2;
            };

            Ara vert(Giris g)
            {
                Ara a;
                a.dunya = TransformObjectToWorld(g.konum.xyz);
                a.ekran = TransformWorldToHClip(a.dunya);
                a.isik = half4(min(OrtamIsik(a.dunya) * _IsikEtkisi, 1.5), g.renk.a);
                a.sis = ComputeFogFactor(a.ekran.z);
                return a;
            }

            float Disinda(float2 p, float4 r)
            {
                return 1.0 - step(r.x, p.x) * step(p.x, r.z) * step(r.y, p.y) * step(p.y, r.w);
            }

            half4 frag(Ara a) : SV_Target
            {
                float2 p = (a.dunya.xz + _Time.y * _Kayma.xy) * _Olcek + _Tohum;
                float n = OrtamFbm(p);
                // Basamak kenarını piksel gürültüsüyle dağıt: düz kontur çizgisi yerine PS1 usulü noktalı geçiş
                float titrek = (OrtamHash(floor(a.ekran.xy) + _Tohum) - 0.5) * _Titrek / _Kademe;
                float m = OrtamKademe(saturate(smoothstep(0.32, 0.82, n) + titrek), _Kademe);
                float alfa = _Renk.a * m * a.isik.a * _OrtamYerSisiCarpan
                           * OrtamYakinSolma(a.dunya, _YakinBas, _YakinBoy)
                           * Disinda(a.dunya.xz, _OrtamIc0) * Disinda(a.dunya.xz, _OrtamIc1) * Disinda(a.dunya.xz, _OrtamIc2);
                half3 renk = MixFog(_Renk.rgb + a.isik.rgb, a.sis);
                return half4(renk, saturate(alfa));
            }
            ENDHLSL
        }
    }
}
