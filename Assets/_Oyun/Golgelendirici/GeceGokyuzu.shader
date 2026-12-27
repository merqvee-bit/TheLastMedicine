// Gece gökyüzü: ufukta sis rengi, tepede koyu renk, ana ışığın geldiği yönde ay.
// Ufuk rengini doğrudan sisten aldığı için uzaktaki binalar gökyüzüne dikişsiz karışır.
Shader "Oyun/Gece Gokyuzu"
{
    Properties
    {
        _TepeRengi ("Tepe rengi", Color) = (0.075, 0.1, 0.14, 1)
        _SisYuksekligi ("Sisin göğe yükselmesi", Range(0.05, 1)) = 0.45
        _AyRengi ("Ay rengi", Color) = (0.68, 0.77, 0.86, 1)
        _AyBoyu ("Ay boyu (derece)", Range(0.5, 10)) = 2.2
        _AyHalesi ("Ay halesi", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TepeRengi;
                half4 _AyRengi;
                float _SisYuksekligi;
                float _AyBoyu;
                half _AyHalesi;
            CBUFFER_END

            struct Giris { float4 konum : POSITION; };
            struct Ara { float4 ekran : SV_POSITION; float3 yon : TEXCOORD0; };

            Ara vert(Giris g)
            {
                Ara a;
                a.ekran = TransformObjectToHClip(g.konum.xyz);
                a.yon = g.konum.xyz;
                return a;
            }

            half4 frag(Ara a) : SV_Target
            {
                float3 yon = normalize(a.yon);

                // Ufuktan tepeye geçiş
                float yukseklik = smoothstep(0.0, _SisYuksekligi, yon.y);
                half3 renk = lerp(unity_FogColor.rgb, _TepeRengi.rgb, yukseklik);

                // Ay: ana ışık yönüyle aradaki açıya göre disk + hale
                float aci = degrees(acos(clamp(dot(yon, _MainLightPosition.xyz), -1.0, 1.0)));
                half hale = _AyHalesi * exp(-aci / 8.0);
                half disk = step(aci, _AyBoyu);
                renk += _AyRengi.rgb * saturate(hale + disk);

                return half4(renk, 1);
            }
            ENDHLSL
        }
    }
}
