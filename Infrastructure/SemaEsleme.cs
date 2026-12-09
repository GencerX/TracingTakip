using Domain;

namespace Infrastructure;

// Kolon rolleri yalnızca okunan ada göre seçilir. İkinci bir yetki düzeni kurulmaz.
public static class SemaEsleme
{
    public const string SemaAdi = "dbo";
    public const string MusteriKoduAdi = "customerCode";
    public const string MusteriTabloAdi = "Tracing_Customer_Info";
    public const string HareketTabloAdi = "Tracing_History";
    public const string UnvanAdi = "Title";
    public const string YukleyiciAdi = "Yukleyici";

    private static readonly string[] SifreAdlari = ["password", "sifre", "parola", "pass", "pwd"];
    private static readonly string[] PasifAdlari = ["pasif", "passive", "ispassive", "ispasif"];
    private static readonly string[] AktifAdlari = ["aktif", "active", "isactive", "isaktif"];
    private static readonly string[] YoneticiAdlari = ["admin", "isadmin", "yonetici", "isyonetici", "yetkili"];

    public sealed record TabloKimligi(string Sema, string Tablo, IReadOnlyList<SemaKolonu> Kolonlar);

    public sealed record Karar(
        string? Hata,
        TabloKimligi? Giris,
        TabloKimligi? Hareket,
        string? MusteriKoduKolonu,
        string? SifreKolonu,
        string? PasifKolonu,
        bool PasifTersi,
        string? YoneticiKolonu,
        string? SirketKolonu,
        string? UnvanKolonu,
        TabloKimligi? MusteriBilgi);

    public static Karar Coz(IReadOnlyList<SemaKolonu> tumu)
    {
        var tablolar = tumu
            .GroupBy(k => (k.Sema, k.Tablo), StringTupleComparer.Instance)
            .Select(g => new TabloKimligi(g.Key.Sema, g.Key.Tablo, g.ToList()))
            .ToList();

        var bilgiAday = tablolar.Where(t => TabloBu(t, SemaAdi, MusteriTabloAdi)).ToList();
        if (bilgiAday.Count != 1)
        {
            var adlar = bilgiAday.Count == 0
                ? "(dbo.Tracing_Customer_Info yok)"
                : string.Join(", ", bilgiAday.Select(Ad));
            return Hatali(tumu, $"dbo.Tracing_Customer_Info seçilemedi. Adaylar: {adlar}.");
        }

        var bilgi = bilgiAday[0];
        if (Kolon(bilgi, MusteriKoduAdi) is null)
            return Hatali(tumu, "dbo.Tracing_Customer_Info tablosunda customerCode kolonu yok.");
        if (SifreKolonu(bilgi) is null)
            return Hatali(tumu, "dbo.Tracing_Customer_Info tablosunda şifre kolonu (password, sifre, parola) bulunamadı.");

        var unvan = Kolon(bilgi, UnvanAdi);
        if (unvan is null)
            return Hatali(tumu, "dbo.Tracing_Customer_Info tablosunda Title kolonu yok. TracingCustomerId kullanılmadı.");

        var historyAday = tablolar.Where(t => TabloBu(t, SemaAdi, HareketTabloAdi)).ToList();
        if (historyAday.Count != 1)
        {
            var adlar = historyAday.Count == 0
                ? "(dbo.Tracing_History yok)"
                : string.Join(", ", historyAday.Select(Ad));
            return Hatali(tumu, $"dbo.Tracing_History seçilemedi. Adaylar: {adlar}.");
        }

        var hareket = historyAday[0];
        var yukleyici = Kolon(hareket, YukleyiciAdi);
        if (yukleyici is null)
            return Hatali(tumu, "dbo.Tracing_History tablosunda Yukleyici kolonu yok. TracingCustomerId kullanılmadı.");

        var pasif = Kolon(bilgi, PasifAdlari);
        var aktif = pasif is null ? Kolon(bilgi, AktifAdlari) : null;

        return new Karar(
            null,
            bilgi,
            hareket,
            Kolon(bilgi, MusteriKoduAdi)!.Kolon,
            SifreKolonu(bilgi)!.Kolon,
            (pasif ?? aktif)?.Kolon,
            pasif is null && aktif is not null,
            Kolon(bilgi, YoneticiAdlari)?.Kolon,
            yukleyici.Kolon,
            unvan.Kolon,
            bilgi);
    }

    private static bool TabloBu(TabloKimligi tablo, string sema, string ad) =>
        string.Equals(tablo.Sema, sema, StringComparison.OrdinalIgnoreCase)
        && string.Equals(tablo.Tablo, ad, StringComparison.OrdinalIgnoreCase);

    public static bool YoneticiMi(string? deger)
    {
        if (string.IsNullOrWhiteSpace(deger))
            return false;
        var t = deger.Trim();
        return Esit(t, "1") || Esit(t, "true") || Esit(t, "evet") || Esit(t, "yes")
            || Esit(t, "admin") || Esit(t, "yonetici") || Esit(t, "yönetici");
    }

    public static bool PasifMi(string? deger, bool tersi)
    {
        if (string.IsNullOrWhiteSpace(deger))
            return false;
        var t = deger.Trim();
        var acik = Esit(t, "1") || Esit(t, "true") || Esit(t, "evet") || Esit(t, "yes") || Esit(t, "aktif");
        return tersi ? !acik : acik;
    }

    private static SemaKolonu? SifreKolonu(TabloKimligi tablo)
    {
        var tam = tablo.Kolonlar.Where(k => SifreAdlari.Any(s => string.Equals(k.Kolon, s, StringComparison.OrdinalIgnoreCase))).ToList();
        if (tam.Count == 1)
            return tam[0];
        if (tam.Count > 1)
            return null;
        var iceren = tablo.Kolonlar.Where(k => SifreAdlari.Any(s => k.Kolon.Contains(s, StringComparison.OrdinalIgnoreCase))).ToList();
        return iceren.Count == 1 ? iceren[0] : null;
    }

    private static SemaKolonu? Kolon(TabloKimligi tablo, string ad) =>
        tablo.Kolonlar.FirstOrDefault(k => string.Equals(k.Kolon, ad, StringComparison.OrdinalIgnoreCase));

    private static SemaKolonu? Kolon(TabloKimligi tablo, string[] adlar)
    {
        var bulunan = tablo.Kolonlar.Where(k => adlar.Any(a => string.Equals(k.Kolon, a, StringComparison.OrdinalIgnoreCase))).ToList();
        return bulunan.Count == 1 ? bulunan[0] : null;
    }

    private static string Ad(TabloKimligi t) => $"{t.Sema}.{t.Tablo}";

    private static Karar Hatali(IReadOnlyList<SemaKolonu> tumu, string mesaj)
    {
        var ozet = tumu.Count == 0
            ? " Kolon okunamadı."
            : " Kolonlar: " + string.Join(", ", tumu.Select(k => $"{k.Sema}.{k.Tablo}.{k.Kolon}"));
        return new Karar(mesaj + ozet, null, null, null, null, null, false, null, null, null, null);
    }

    private static bool Esit(string? a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private sealed class StringTupleComparer : IEqualityComparer<(string Sema, string Tablo)>
    {
        public static readonly StringTupleComparer Instance = new();
        public bool Equals((string Sema, string Tablo) x, (string Sema, string Tablo) y) =>
            string.Equals(x.Sema, y.Sema, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Tablo, y.Tablo, StringComparison.OrdinalIgnoreCase);
        public int GetHashCode((string Sema, string Tablo) obj) =>
            HashCode.Combine(obj.Sema.ToLowerInvariant(), obj.Tablo.ToLowerInvariant());
    }
}
