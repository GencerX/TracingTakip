namespace Domain;

// Ekran, tablonun kendi kolonlarını kullanır. Ayrı bir DTO katmanı yok.

public sealed record BaglantiDurumu(bool Acik, string Mesaj, string Kaynak);

public sealed record SemaKolonu(
    string Sema,
    string Tablo,
    string Kolon,
    string VeriTipi,
    int? Uzunluk,
    bool BosBirakilir,
    bool Anahtar);

public sealed class TabloSatiri
{
    public required string Sema { get; init; }
    public required string Tablo { get; init; }
    public Dictionary<string, string?> Degerler { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class GirisOturumu
{
    public required string MusteriKodu { get; init; }
    public required string Baslik { get; init; }
    public bool Yonetici { get; init; }
    public required string GirisSema { get; init; }
    public required string GirisTablo { get; init; }
    public required string HareketSema { get; init; }
    public required string HareketTablo { get; init; }
    public required string MusteriKoduKolonu { get; init; }
    public required string SifreKolonu { get; init; }
    public string? PasifKolonu { get; init; }
    public bool PasifTersi { get; init; }
    public string? YoneticiKolonu { get; init; }
    public string? SirketKolonu { get; init; }
}

public sealed record IslemSonucu(
    bool Tamam,
    string Mesaj,
    IReadOnlyList<SemaKolonu> Kolonlar,
    IReadOnlyList<TabloSatiri>? Satirlar = null,
    GirisOturumu? Oturum = null);
