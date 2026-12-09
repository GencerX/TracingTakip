namespace UI;

public static class BaglantiKaynagi
{
    public const string Anahtar = "TracingTakip";

    public static (string? Dize, string Kaynak) Bul(IConfiguration yapilandirma, string icerikKoku)
    {
        var dosya = Path.Combine(icerikKoku, "connection.local.txt");
        if (File.Exists(dosya))
        {
            var metin = File.ReadAllText(dosya).Trim().TrimStart('\uFEFF');
            if (metin.Length > 0)
                return (metin, "connection.local.txt");
        }

        var ayar = yapilandirma.GetConnectionString(Anahtar);
        if (!string.IsNullOrWhiteSpace(ayar))
            return (ayar.Trim(), "ConnectionStrings:TracingTakip");

        return (null, "yok");
    }
}
