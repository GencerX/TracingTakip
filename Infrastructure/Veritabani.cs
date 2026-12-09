using System.Data;
using System.Globalization;
using Domain;
using Microsoft.Data.SqlClient;

namespace Infrastructure;

// Doğrudan SqlClient. Depo (repository) arayüzü yok.
// Şifre, tabloda nasıl duruyorsa öyle karşılaştırılır; mevcut satırlar kendiliğinden yeniden yazılmaz.
public sealed class Veritabani
{
    private static readonly object Kilit = new();
    private static (DateTimeOffset Zaman, BaglantiDurumu Durum)? Onbellek;

    private readonly string? _dize;

    public Veritabani(string? dize, string kaynak)
    {
        _dize = string.IsNullOrWhiteSpace(dize) ? null : dize.Trim();
        Kaynak = kaynak;
    }

    public string Kaynak { get; }

    public BaglantiDurumu Dene()
    {
        lock (Kilit)
        {
            if (Onbellek is { } hit && DateTimeOffset.UtcNow - hit.Zaman < TimeSpan.FromSeconds(20))
                return hit.Durum;
        }

        var durum = DeneIc();
        lock (Kilit)
            Onbellek = (DateTimeOffset.UtcNow, durum);
        return durum;
    }

    public IslemSonucu GirisYap(string musteriKodu, string sifre)
    {
        if (string.IsNullOrWhiteSpace(musteriKodu) || string.IsNullOrWhiteSpace(sifre))
            return Bos("Müşteri kodu ve şifre gerekli.");

        var durum = Dene();
        if (!durum.Acik)
            return Bos(durum.Mesaj);

        try
        {
            var kolonlar = SemayiOku();
            var karar = SemaEsleme.Coz(kolonlar);
            if (karar.Hata is not null || karar.Giris is null || karar.Hareket is null
                || karar.MusteriKoduKolonu is null || karar.SifreKolonu is null)
                return new IslemSonucu(false, karar.Hata ?? "Şema eşlenemedi.", kolonlar);

            var satirlar = Oku(
                karar.Giris,
                karar.Giris.Kolonlar.Select(k => k.Kolon).ToList(),
                $"WHERE {K(karar.MusteriKoduKolonu)} = @kod",
                new SqlParameter("@kod", SqlDbType.NVarChar, 200) { Value = musteriKodu.Trim() });

            if (satirlar.Count == 0)
                return new IslemSonucu(false, "Müşteri kodu veya şifre hatalı.", kolonlar);
            if (satirlar.Count > 1)
                return new IslemSonucu(false, "Bu müşteri kodu birden fazla satıra denk geliyor.", kolonlar);

            var satir = satirlar[0];
            var saklanan = satir.Degerler.TryGetValue(karar.SifreKolonu, out var deger) ? deger : null;
            if (!string.Equals(saklanan ?? "", sifre, StringComparison.Ordinal))
                return new IslemSonucu(false, "Müşteri kodu veya şifre hatalı.", kolonlar);

            if (karar.PasifKolonu is not null
                && SemaEsleme.PasifMi(satir.Degerler.GetValueOrDefault(karar.PasifKolonu), karar.PasifTersi))
                return new IslemSonucu(false, "Kullanıcı pasif.", kolonlar);

            var yonetici = karar.YoneticiKolonu is not null
                && SemaEsleme.YoneticiMi(satir.Degerler.GetValueOrDefault(karar.YoneticiKolonu));
            var baslik = UnvaniOku(karar, satir, musteriKodu.Trim());

            var oturum = new GirisOturumu
            {
                MusteriKodu = musteriKodu.Trim(),
                Baslik = baslik,
                Yonetici = yonetici,
                GirisSema = karar.Giris.Sema,
                GirisTablo = karar.Giris.Tablo,
                HareketSema = karar.Hareket.Sema,
                HareketTablo = karar.Hareket.Tablo,
                MusteriKoduKolonu = karar.MusteriKoduKolonu,
                SifreKolonu = karar.SifreKolonu,
                PasifKolonu = karar.PasifKolonu,
                PasifTersi = karar.PasifTersi,
                YoneticiKolonu = karar.YoneticiKolonu,
                SirketKolonu = karar.SirketKolonu
            };

            var not = yonetici
                ? "Yönetici girişi. Hareketlerin tamamı görünür."
                : string.IsNullOrEmpty(baslik)
                    ? "Giriş tamam. Title boş; şirket kullanıcısına hareket gösterilmez."
                    : "Giriş tamam. Yalnız Yukleyici değeri bu Title ile eşleşen hareketler görünür.";
            if (karar.YoneticiKolonu is null)
                not += " Yönetici kolonu bulunamadı; kullanıcı yönetimi kapalı.";

            return new IslemSonucu(true, not, kolonlar, null, oturum);
        }
        catch (Exception ex)
        {
            return Bos(Temizle(ex));
        }
    }

    public IslemSonucu KullanicilariGetir(GirisOturumu? oturum)
    {
        if (oturum is not { Yonetici: true })
            return Bos("Şirket kullanıcısı kullanıcı yönetemez.");

        var durum = Dene();
        if (!durum.Acik)
            return Bos(durum.Mesaj);

        try
        {
            var kolonlar = SemayiOku();
            var girisKolonlari = kolonlar.Where(k => TabloEsit(k, oturum.GirisSema, oturum.GirisTablo)).ToList();
            var goster = girisKolonlari.Where(k => !string.Equals(k.Kolon, oturum.SifreKolonu, StringComparison.OrdinalIgnoreCase)).ToList();
            var satirlar = Oku(
                new SemaEsleme.TabloKimligi(oturum.GirisSema, oturum.GirisTablo, girisKolonlari),
                goster.Select(k => k.Kolon).ToList(),
                "",
                null);
            return new IslemSonucu(true, $"{oturum.GirisSema}.{oturum.GirisTablo}", goster, satirlar);
        }
        catch (Exception ex)
        {
            return Bos(Temizle(ex));
        }
    }

    public IslemSonucu KullaniciKaydet(GirisOturumu? oturum, string musteriKodu, string? sifre, bool pasif)
    {
        if (oturum is not { Yonetici: true })
            return Bos("Şirket kullanıcısı kullanıcı yönetemez.");
        if (string.IsNullOrWhiteSpace(musteriKodu))
            return Bos("Müşteri kodu gerekli.");

        var durum = Dene();
        if (!durum.Acik)
            return Bos(durum.Mesaj);

        try
        {
            using var conn = Ac();
            var varMi = Say(conn, oturum.GirisSema, oturum.GirisTablo, oturum.MusteriKoduKolonu, musteriKodu.Trim()) > 0;
            if (!varMi && string.IsNullOrEmpty(sifre))
                return Bos("Yeni kullanıcı için şifre gerekli.");

            var setler = new List<string>();
            using var cmd = conn.CreateCommand();
            if (!string.IsNullOrEmpty(sifre))
            {
                setler.Add($"{K(oturum.SifreKolonu)} = @sifre");
                cmd.Parameters.Add(new SqlParameter("@sifre", SqlDbType.NVarChar, 400) { Value = sifre });
            }

            string? pasifNotu = null;
            if (oturum.PasifKolonu is not null)
            {
                var yazilacak = oturum.PasifTersi ? !pasif : pasif;
                setler.Add($"{K(oturum.PasifKolonu)} = @pasif");
                cmd.Parameters.Add(new SqlParameter("@pasif", yazilacak));
            }
            else if (pasif)
            {
                pasifNotu = " Pasif kolonu tabloda yok; pasif işareti yazılmadı.";
            }

            cmd.Parameters.Add(new SqlParameter("@kod", SqlDbType.NVarChar, 200) { Value = musteriKodu.Trim() });
            if (varMi)
            {
                if (setler.Count == 0)
                    return Bos(pasifNotu ?? "Değişecek şifre veya pasif kolonu yok.");
                cmd.CommandText = $"UPDATE {K(oturum.GirisSema)}.{K(oturum.GirisTablo)} SET {string.Join(", ", setler)} WHERE {K(oturum.MusteriKoduKolonu)} = @kod";
            }
            else
            {
                var kolonlar = new List<string> { K(oturum.MusteriKoduKolonu) };
                var degerler = new List<string> { "@kod" };
                if (!string.IsNullOrEmpty(sifre))
                {
                    kolonlar.Add(K(oturum.SifreKolonu));
                    degerler.Add("@sifre");
                }
                if (oturum.PasifKolonu is not null)
                {
                    kolonlar.Add(K(oturum.PasifKolonu));
                    degerler.Add("@pasif");
                }
                cmd.CommandText = $"INSERT INTO {K(oturum.GirisSema)}.{K(oturum.GirisTablo)} ({string.Join(", ", kolonlar)}) VALUES ({string.Join(", ", degerler)})";
            }

            cmd.ExecuteNonQuery();
            var liste = KullanicilariGetir(oturum);
            var mesaj = (varMi ? "Kullanıcı güncellendi." : "Kullanıcı oluşturuldu.") + (pasifNotu ?? "");
            return new IslemSonucu(true, mesaj, liste.Kolonlar, liste.Satirlar);
        }
        catch (Exception ex)
        {
            return Bos(Temizle(ex));
        }
    }

    public IslemSonucu HareketleriGetir(GirisOturumu? oturum)
    {
        if (oturum is null)
            return Bos("Önce müşteri kodu ile giriş yapın.");

        var durum = Dene();
        if (!durum.Acik)
            return Bos(durum.Mesaj);

        try
        {
            var kolonlar = SemayiOku().Where(k => TabloEsit(k, oturum.HareketSema, oturum.HareketTablo)).ToList();
            if (!oturum.Yonetici && (string.IsNullOrEmpty(oturum.SirketKolonu) || string.IsNullOrEmpty(oturum.Baslik)))
            {
                return new IslemSonucu(
                    false,
                    "Title boş. Tracing_History.Yukleyici eşlemesi yapılamadı; şirket kullanıcısına satır gösterilmez.",
                    kolonlar);
            }

            string filtre = "";
            SqlParameter? parametre = null;
            if (!oturum.Yonetici)
            {
                filtre = $"WHERE {K(oturum.SirketKolonu!)} = @unvan";
                parametre = new SqlParameter("@unvan", SqlDbType.NVarChar, 400) { Value = oturum.Baslik };
            }

            var satirlar = Oku(
                new SemaEsleme.TabloKimligi(oturum.HareketSema, oturum.HareketTablo, kolonlar),
                kolonlar.Select(k => k.Kolon).ToList(),
                filtre,
                parametre,
                500);
            var mesaj = oturum.Yonetici
                ? $"{oturum.HareketSema}.{oturum.HareketTablo} · bütün şirketler"
                : $"{oturum.HareketSema}.{oturum.HareketTablo} · {oturum.SirketKolonu} = {oturum.Baslik}";
            return new IslemSonucu(true, mesaj, kolonlar, satirlar);
        }
        catch (Exception ex)
        {
            return Bos(Temizle(ex));
        }
    }

    private string UnvaniOku(SemaEsleme.Karar karar, TabloSatiri girisSatiri, string musteriKodu)
    {
        if (karar.MusteriBilgi is null || string.IsNullOrEmpty(karar.UnvanKolonu))
            return "";

        if (string.Equals(karar.Giris!.Sema, karar.MusteriBilgi.Sema, StringComparison.OrdinalIgnoreCase)
            && string.Equals(karar.Giris.Tablo, karar.MusteriBilgi.Tablo, StringComparison.OrdinalIgnoreCase))
            return TemizUnvan(girisSatiri.Degerler.GetValueOrDefault(karar.UnvanKolonu));

        var kodKolonu = karar.MusteriBilgi.Kolonlar
            .First(k => string.Equals(k.Kolon, SemaEsleme.MusteriKoduAdi, StringComparison.OrdinalIgnoreCase))
            .Kolon;
        var satirlar = Oku(
            karar.MusteriBilgi,
            [karar.UnvanKolonu],
            $"WHERE {K(kodKolonu)} = @kod",
            new SqlParameter("@kod", SqlDbType.NVarChar, 200) { Value = musteriKodu });
        if (satirlar.Count != 1)
            return "";
        return TemizUnvan(satirlar[0].Degerler.GetValueOrDefault(karar.UnvanKolonu));
    }

    private static string TemizUnvan(string? deger) =>
        string.IsNullOrWhiteSpace(deger) ? "" : deger.Trim();

    private List<SemaKolonu> SemayiOku()
    {
        using var conn = Ac();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT c.TABLE_SCHEMA,
                   c.TABLE_NAME,
                   c.COLUMN_NAME,
                   c.DATA_TYPE,
                   c.CHARACTER_MAXIMUM_LENGTH,
                   c.IS_NULLABLE,
                   CASE WHEN pk.COLUMN_NAME IS NULL THEN 0 ELSE 1 END
            FROM INFORMATION_SCHEMA.COLUMNS c
            INNER JOIN INFORMATION_SCHEMA.TABLES t
              ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME
            LEFT JOIN (
                SELECT ku.TABLE_SCHEMA, ku.TABLE_NAME, ku.COLUMN_NAME
                FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
                JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE ku
                  ON tc.CONSTRAINT_NAME = ku.CONSTRAINT_NAME
                 AND tc.TABLE_SCHEMA = ku.TABLE_SCHEMA
                 AND tc.TABLE_NAME = ku.TABLE_NAME
                WHERE tc.CONSTRAINT_TYPE = 'PRIMARY KEY'
            ) pk
              ON pk.TABLE_SCHEMA = c.TABLE_SCHEMA
             AND pk.TABLE_NAME = c.TABLE_NAME
             AND pk.COLUMN_NAME = c.COLUMN_NAME
            WHERE t.TABLE_TYPE = 'BASE TABLE'
            ORDER BY c.TABLE_SCHEMA, c.TABLE_NAME, c.ORDINAL_POSITION
            """;

        var kolonlar = new List<SemaKolonu>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            kolonlar.Add(new SemaKolonu(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : Convert.ToInt32(reader.GetValue(4)),
                string.Equals(reader.GetString(5), "YES", StringComparison.OrdinalIgnoreCase),
                Convert.ToInt32(reader.GetValue(6)) == 1));
        }

        return kolonlar;
    }

    private List<TabloSatiri> Oku(
        SemaEsleme.TabloKimligi tablo,
        IReadOnlyList<string> kolonAdlari,
        string where,
        SqlParameter? parametre,
        int? ustSinir = null)
    {
        if (kolonAdlari.Count == 0)
            return [];

        using var conn = Ac();
        using var cmd = conn.CreateCommand();
        var liste = string.Join(", ", kolonAdlari.Select(K));
        var top = ustSinir is int n ? $"TOP ({n}) " : "";
        cmd.CommandText = $"SELECT {top}{liste} FROM {K(tablo.Sema)}.{K(tablo.Tablo)} {where}";
        if (parametre is not null)
            cmd.Parameters.Add(parametre);

        var satirlar = new List<TabloSatiri>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var degerler = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < reader.FieldCount; i++)
            {
                degerler[reader.GetName(i)] = reader.IsDBNull(i)
                    ? null
                    : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture);
            }

            satirlar.Add(new TabloSatiri { Sema = tablo.Sema, Tablo = tablo.Tablo, Degerler = degerler });
        }

        return satirlar;
    }

    private static int Say(SqlConnection conn, string sema, string tablo, string kolon, string kod)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM {K(sema)}.{K(tablo)} WHERE {K(kolon)} = @kod";
        cmd.Parameters.Add(new SqlParameter("@kod", SqlDbType.NVarChar, 200) { Value = kod });
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private BaglantiDurumu DeneIc()
    {
        if (_dize is null)
        {
            return new BaglantiDurumu(
                false,
                "Bağlantı dizesi yok. UI/connection.local.txt dosyasını ekleyin, user-secrets ile ConnectionStrings:TracingTakip değerini verin veya ConnectionStrings__TracingTakip ortam değişkenini ayarlayın.",
                Kaynak);
        }

        try
        {
            using var conn = Ac();
            return new BaglantiDurumu(true, "SQL bağlantısı açıldı.", Kaynak);
        }
        catch (Exception ex)
        {
            return new BaglantiDurumu(false, Temizle(ex), Kaynak);
        }
    }

    private SqlConnection Ac()
    {
        if (_dize is null)
            throw new InvalidOperationException("Bağlantı dizesi yok.");

        // Dosyadaki dize olduğu gibi gider. SqlConnectionStringBuilder parolayı
        // yeniden yazar; sonda '!' olan değer düşebilir veya tırnaklanabilir.
        var conn = new SqlConnection(ZamanAsimiEkli(_dize));
        try
        {
            conn.Open();
            return conn;
        }
        catch
        {
            conn.Dispose();
            throw;
        }
    }

    private static string ZamanAsimiEkli(string dize)
    {
        if (dize.Contains("Connect Timeout=", StringComparison.OrdinalIgnoreCase)
            || dize.Contains("Connection Timeout=", StringComparison.OrdinalIgnoreCase))
            return dize;

        return dize.EndsWith(';') ? dize + "Connect Timeout=8" : dize + ";Connect Timeout=8";
    }

    private string Temizle(Exception ex)
    {
        var metin = ex is SqlException ? ex.Message : ex.GetBaseException().Message;
        if (string.IsNullOrEmpty(_dize) || string.IsNullOrEmpty(metin))
            return metin;

        metin = metin.Replace(_dize, "[bağlantı dizesi]", StringComparison.Ordinal);
        var parola = ParolaDegeri(_dize);
        if (!string.IsNullOrEmpty(parola))
            metin = metin.Replace(parola, "******", StringComparison.Ordinal);

        return metin;
    }

    private static string? ParolaDegeri(string dize)
    {
        foreach (var parca in dize.Split(';'))
        {
            var i = parca.IndexOf('=');
            if (i <= 0)
                continue;
            var ad = parca[..i].Trim();
            if (!ad.Equals("Password", StringComparison.OrdinalIgnoreCase)
                && !ad.Equals("Pwd", StringComparison.OrdinalIgnoreCase))
                continue;
            return parca[(i + 1)..];
        }

        return null;
    }

    private static bool TabloEsit(SemaKolonu kolon, string sema, string tablo) =>
        string.Equals(kolon.Sema, sema, StringComparison.OrdinalIgnoreCase)
        && string.Equals(kolon.Tablo, tablo, StringComparison.OrdinalIgnoreCase);

    private static string K(string ad)
    {
        if (string.IsNullOrWhiteSpace(ad) || ad.Any(c => !(char.IsLetterOrDigit(c) || c == '_')))
            throw new InvalidOperationException("Geçersiz kolon veya tablo adı.");
        return "[" + ad + "]";
    }

    private static IslemSonucu Bos(string mesaj) => new(false, mesaj, []);
}
