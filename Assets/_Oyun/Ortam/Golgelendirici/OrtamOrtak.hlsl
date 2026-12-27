// Ortam gölgelendiricilerinin ortak parçaları: ucuz gürültü, kademe (az renk), kameraya yakın solma, ortam ışık dizisi.
#ifndef ORTAM_ORTAK_INCLUDED
#define ORTAM_ORTAK_INCLUDED

float OrtamHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float OrtamGurultu(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = OrtamHash(i);
    float b = OrtamHash(i + float2(1, 0));
    float c = OrtamHash(i + float2(0, 1));
    float d = OrtamHash(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float OrtamFbm(float2 p)
{
    return OrtamGurultu(p) * 0.55 + OrtamGurultu(p * 2.03 + 17.1) * 0.3 + OrtamGurultu(p * 4.1 + 3.7) * 0.15;
}

// PS1 hissi: yumuşak geçişi birkaç basamağa indirir
float OrtamKademe(float x, float n)
{
    return floor(x * n + 0.5) / n;
}

// Saydam katman kameranın dibinde görünmez: ekranı doldurmaz, oyuncunun önünü kapatmaz
float OrtamYakinSolma(float3 posWS, float bas, float boy)
{
    return saturate((distance(posWS, _WorldSpaceCameraPos) - bas) / max(boy, 0.01));
}

// ---- Ortam ışık dizisi (OrtamYonetici her kare yazar; boyu C# tarafındaki EnCokIsik ile aynı olmalı) ----
// Şehrin nokta ve koni ışıkları. URP'nin nesne başına 8 ışık sınırından bağımsızdır.
#define ORTAM_EN_COK_ISIK 32
float4 _OrtamIsikKonum[ORTAM_EN_COK_ISIK];   // xyz = dünya konumu, w = 1 / menzil²
float4 _OrtamIsikRenk[ORTAM_EN_COK_ISIK];    // rgb = renk x şiddet (lineer), a = koni: 1 / (cos iç - cos dış); nokta ışıkta 0
float4 _OrtamIsikYon[ORTAM_EN_COK_ISIK];     // xyz = ışığın baktığı yönün tersi, w = koni: -cos dış x a; nokta ışıkta 1
float _OrtamIsikSayisi;

// URP'nin uzaklık ve koni zayıflamasıyla aynı hesap (köşe başına çağrılır)
half3 OrtamIsik(float3 posWS)
{
    half3 toplam = 0;
    for (int i = 0; i < ORTAM_EN_COK_ISIK; i++)
    {
        if (i >= _OrtamIsikSayisi) break;
        float3 fark = _OrtamIsikKonum[i].xyz - posWS;
        float d2 = max(dot(fark, fark), 0.0001);
        float oran = d2 * _OrtamIsikKonum[i].w;
        float yumusak = saturate(1.0 - oran * oran);
        float uzaklik = yumusak * yumusak / d2;
        float koni = saturate(dot(_OrtamIsikYon[i].xyz, fark * rsqrt(d2)) * _OrtamIsikRenk[i].a + _OrtamIsikYon[i].w);
        toplam += _OrtamIsikRenk[i].rgb * (uzaklik * koni * koni);
    }
    return toplam;
}

#endif
