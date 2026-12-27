// Ortamın gökyüzü: ufukta sis rengi (uzak binalar dikişsiz karışır), uzak şehir silueti ve birkaç sıcak pencere,
// yıldızlar, yavaş kayan bulutlar (ay tarafı açık kenarlı), ay diski ve halesi. Doku kullanmaz, birkaç basamağa indirilir.
Shader "Oyun/Ortam Gokyuzu"
{
    Properties
    {
        _TepeRengi ("Tepe rengi", Color) = (0.05, 0.07, 0.105, 1)
        _SisBas ("Sis bandının bittiği yükseklik", Range(0, 0.5)) = 0.06
        _SisBoy ("Sisten tepeye geçiş", Range(0.05, 1)) = 0.35
        _AyRengi ("Ay rengi", Color) = (0.8, 0.86, 0.9, 1)
        _AyBoyu ("Ay boyu (derece)", Range(0.5, 10)) = 2.6
        _AyHalesi ("Ay halesi", Range(0, 1)) = 0.3
        _BulutRengi ("Bulut rengi", Color) = (0.1, 0.12, 0.16, 1)
        _BulutKenar ("Bulutun ay kenarı", Color) = (0.32, 0.36, 0.42, 1)
        _BulutOrtusu ("Bulut örtüsü", Range(0, 1)) = 0.5
        _BulutHizi ("Bulut hızı", Range(0, 0.1)) = 0.012
        _YildizYog ("Yıldız yoğunluğu", Range(0, 1)) = 0.25
        _YildizPar ("Yıldız parlaklığı", Range(0, 2)) = 0.7
        _SiluetRengi ("Siluet rengi", Color) = (0.1, 0.125, 0.15, 1)
        _SiluetYuk ("Siluet yüksekliği", Range(0, 0.3)) = 0.07
        _SiluetKoyu ("Siluet koyuluğu", Range(0, 1)) = 0.55
        _PencereSik ("Pencere sıklığı", Range(0, 1)) = 0.04
        _PencereRengi ("Pencere rengi", Color) = (0.55, 0.38, 0.2, 1)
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "OrtamOrtak.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TepeRengi, _AyRengi, _BulutRengi, _BulutKenar, _SiluetRengi, _PencereRengi;
                float _SisBas, _SisBoy, _AyBoyu, _AyHalesi, _BulutOrtusu, _BulutHizi;
                float _YildizYog, _YildizPar, _SiluetYuk, _SiluetKoyu, _PencereSik;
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

            // Bir siluet katmanı: ufuk boyunca rastgele boyda bina kutuları. 1 = bina, pencere ışığı ayrı döner.
            float Siluet(float az01, float y, float adet, float boy, float tohum, out float pencere)
            {
                float hucre = floor(az01 * adet);
                float h = OrtamHash(float2(hucre, tohum));
                float h2 = OrtamHash(float2(hucre + 31.7, tohum * 1.3));
                float yukseklik = boy * (0.25 + 0.75 * h * h);
                if (h2 < 0.12) yukseklik *= 2.2;   // arada bir kule
                if (h2 > 0.9) yukseklik *= 0.25;   // boşluk
                float bina = step(y, yukseklik) * step(-0.02, y);
                // Pencere ızgarası: binanın içinde küçük kareler, çok azı yanık
                float2 pg = float2(az01 * adet * 5.0, y * 520.0);
                float2 pid = floor(pg);
                float2 pf = frac(pg);
                float yanik = step(OrtamHash(pid + tohum * 7.0), _PencereSik);
                float ic = step(0.3, pf.x) * step(pf.x, 0.75) * step(0.3, pf.y) * step(pf.y, 0.75);
                pencere = bina * yanik * ic * step(y, yukseklik - 0.004);
                return bina;
            }

            half4 frag(Ara a) : SV_Target
            {
                float3 yon = normalize(a.yon);
                float y = yon.y;
                half3 sis = unity_FogColor.rgb;

                // Ufuktan tepeye: alt bant düz sis rengi; uzaktaki sisli binalar gökyüzünden açık kutu gibi durmaz
                float t = smoothstep(_SisBas, _SisBas + _SisBoy, y);
                half3 renk = lerp(sis, _TepeRengi.rgb, t);

                float3 ayYon = _MainLightPosition.xyz;
                float aci = degrees(acos(clamp(dot(yon, ayYon), -1.0, 1.0)));

                // Bulut maskesi (yıldızı ve ayı örter)
                float2 buv = yon.xz / (max(y, 0.0) + 0.12) * 0.6 + _Time.y * _BulutHizi * float2(1.0, 0.35);
                float n = OrtamFbm(buv * 1.6);
                float bulut = smoothstep(1.0 - _BulutOrtusu - 0.12, 1.0 - _BulutOrtusu + 0.22, n);
                bulut = OrtamKademe(bulut, 5.0) * smoothstep(_SisBas, _SisBas + 0.25, y);

                // Yıldızlar: açıyla eşit hücreler, hücrenin ortasında tek nokta. Sisli gecede seyrek ve sönük.
                if (y > 0.1)
                {
                    float el = asin(y);
                    float az = atan2(yon.x, yon.z);
                    float2 g = float2(az * cos(el), el) / 0.0075;
                    float2 id = floor(g);
                    float2 f = abs(frac(g) - 0.5);
                    float h = OrtamHash(id);
                    float yildiz = step(1.0 - _YildizYog * 0.02, h) * step(max(f.x, f.y), 0.3);
                    float kirp = 0.55 + 0.45 * sin(_Time.y * (1.5 + h * 6.0) + h * 40.0);
                    renk += yildiz * _YildizPar * kirp * t * t * (1.0 - bulut);
                }

                // Ay diski (yüzeyinde birkaç koyu leke) ve bulutlar
                half disk = step(aci, _AyBoyu) * (0.82 + 0.18 * OrtamKademe(OrtamGurultu(yon.xy * 260.0), 3.0));
                renk = lerp(renk, _AyRengi.rgb, disk);
                float ayYakin = exp(-aci / 22.0);
                half3 bulutRenk = lerp(_BulutRengi.rgb, _BulutKenar.rgb, OrtamKademe(ayYakin, 5.0));
                renk = lerp(renk, bulutRenk, bulut * 0.92);
                half hale = _AyHalesi * exp(-aci / 6.0);
                renk += _AyRengi.rgb * hale * (1.0 - bulut * 0.5);

                // Uzak şehir silueti: iki katman, uzak olan sise daha çok karışır
                float az01 = atan2(yon.x, yon.z) / 6.2831853 + 0.5;
                float p1, p2;
                float uzak = Siluet(az01, y, 260.0, _SiluetYuk * 0.7, 3.1, p1);
                float yakin = Siluet(az01 + 0.37, y, 140.0, _SiluetYuk, 9.7, p2);
                half3 uzakRenk = lerp(sis, _SiluetRengi.rgb, _SiluetKoyu * 0.55);
                half3 yakinRenk = lerp(sis, _SiluetRengi.rgb, _SiluetKoyu);
                renk = lerp(renk, uzakRenk, uzak);
                renk = lerp(renk, yakinRenk, yakin);
                renk += _PencereRengi.rgb * saturate(p1 * (1.0 - yakin) * 0.6 + p2);

                if (y < 0.0) renk = lerp(renk, sis, saturate(-y * 20.0));
                return half4(renk, 1);
            }
            ENDHLSL
        }
    }
}
