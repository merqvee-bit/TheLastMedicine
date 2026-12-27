// "Turuncu = işine yarar": toplanabilir eşyanın ve ERZAK yazısının üstüne binen sıcak ışıma. Aynı mesh ikinci kez çizilir;
// alttaki malzemeye dokunulmaz, ışık eklenmez. Nabzı OrtamYonetici yazar (_OrtamEsyaNabiz, 0..1).
Shader "Oyun/Ortam Esya"
{
    Properties
    {
        [MainTexture] _BaseMap ("Doku (yalnız saydamlığı: yazının harfleri)", 2D) = "white" {}
        _Renk ("Renk", Color) = (1, 0.45, 0.08, 1)
        _Guc ("Güç", Range(0, 4)) = 1
        _Taban ("Yüzeyin tamamı", Range(0, 1)) = 0.35
        _Kenar ("Kenarlar", Range(0, 2)) = 0.8
        _Ortme ("Alttaki rengi örtme", Range(0, 1)) = 0
        _NabizDip ("Nabzın en sönük anı", Range(0, 1)) = 0.2
        _YakinPay ("Yakındaki payı (göz yormasın)", Range(0, 1)) = 0.5
        _SisDirenci ("Sise direnç", Range(0, 1)) = 0.8
        _Sisme ("Şişme (m)", Float) = 0.004
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "IsikAlmaz" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1

        Pass
        {
            Name "Esya"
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
                half4 _Renk;
                half _Guc, _Taban, _Kenar, _Ortme, _NabizDip, _YakinPay, _SisDirenci;
                float _Sisme;
            CBUFFER_END
            half _OrtamEsyaNabiz;

            struct Giris { float4 konum : POSITION; float3 yuz : NORMAL; float2 uv : TEXCOORD0; };
            struct Ara { float4 ekran : SV_POSITION; float2 uv : TEXCOORD0; float3 dunya : TEXCOORD1; float3 yuz : TEXCOORD2; float sis : TEXCOORD3; };

            Ara vert(Giris g)
            {
                Ara a;
                a.yuz = TransformObjectToWorldNormal(g.yuz);
                a.dunya = TransformObjectToWorld(g.konum.xyz) + a.yuz * _Sisme;
                a.ekran = TransformWorldToHClip(a.dunya);
                a.uv = TRANSFORM_TEX(g.uv, _BaseMap);
                a.sis = ComputeFogFactor(a.ekran.z);
                return a;
            }

            half4 frag(Ara a) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, a.uv).a - 0.5);
                float3 kameraya = _WorldSpaceCameraPos - a.dunya;
                float uzak = length(kameraya);
                half kenar = 1.0 - saturate(abs(dot(normalize(a.yuz), kameraya / max(uzak, 0.001))));
                half nabiz = lerp(_NabizDip, 1.0h, _OrtamEsyaNabiz);
                half guc = (_Taban + _Kenar * kenar * kenar) * _Guc * nabiz * lerp(_YakinPay, 1.0h, saturate((uzak - 1.5) / 5.0));
                half3 renk = _Renk.rgb * guc;
                half ort = _Ortme * saturate(_Guc) * nabiz;
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    half gor = lerp(ComputeFogIntensity(a.sis), 1.0h, _SisDirenci);
                    renk = lerp(unity_FogColor.rgb * ort, renk, gor);
                #endif
                return half4(renk, ort);
            }
            ENDHLSL
        }
    }
}
