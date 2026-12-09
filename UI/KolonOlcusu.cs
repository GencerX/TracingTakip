using Domain;

namespace UI;

// Genişlik, ekrana gelen SemaKolonu kaydındandır (Tracing_History ve Tracing_Customer_Info).
// Kısa kod dar kalır; ad, yer ve durum alanları daha geniştir.
public static class KolonOlcusu
{
    public static string Genislik(SemaKolonu kolon)
    {
        var tip = (kolon.VeriTipi ?? "").Trim().ToLowerInvariant();
        var parcalar = Parcalar(kolon.Kolon);
        var ad = string.Concat(parcalar);

        if (tip is "bit" or "bool" or "boolean")
            return "96";
        if (tip is "tinyint" or "smallint")
            return "96";
        if (tip is "int" or "bigint")
            return "112";
        if (tip is "decimal" or "numeric" or "money" or "smallmoney" or "float" or "real")
            return "124";
        if (tip is "date")
            return "124";
        if (tip is "time")
            return "112";
        if (tip is "datetime" or "datetime2" or "smalldatetime" or "datetimeoffset")
            return "172";
        if (tip is "uniqueidentifier")
            return "168";
        if (tip is "binary" or "varbinary" or "image" or "timestamp" or "rowversion")
            return "120";

        if (ad == "customercode" || Kod(parcalar))
            return kolon.Uzunluk is int kisa && kisa > 0 && kisa <= 6 ? "104" : "132";

        var taban = MetinTabani(kolon.Uzunluk);
        if (Yer(parcalar))
            return Piksel(Math.Max(taban, 260));
        if (Ad(parcalar) || ad is "title" or "yukleyici")
            return Piksel(Math.Max(taban, 240));
        if (Durum(parcalar))
            return Piksel(Math.Max(taban, 200));
        if (Bayrak(parcalar))
            return "110";
        if (UzunYazi(parcalar) || tip is "text" or "ntext" or "xml")
            return Piksel(Math.Max(taban, 300));

        return Piksel(taban);
    }

    private static int MetinTabani(int? uzunluk)
    {
        if (uzunluk is null)
            return 180;
        if (uzunluk <= 0)
            return 320;
        if (uzunluk <= 4)
            return 96;
        if (uzunluk <= 8)
            return 112;
        if (uzunluk <= 12)
            return 132;
        if (uzunluk <= 20)
            return 164;
        if (uzunluk <= 40)
            return 200;
        if (uzunluk <= 80)
            return 240;
        if (uzunluk <= 160)
            return 280;
        return 320;
    }

    private static string Piksel(int piksel) => Math.Clamp(piksel, 96, 340).ToString();

    private static bool Kod(List<string> parcalar) =>
        parcalar.Any(p => p is "code" or "kod" or "kodu" or "id" or "no" or "nr" or "num" or "plaka"
            or "password" or "sifre" or "parola" or "pass" or "pwd" or "key" or "anahtar");

    private static bool Bayrak(List<string> parcalar) =>
        parcalar.Any(p => p is "pasif" or "passive" or "aktif" or "active" or "admin" or "yonetici"
            or "isadmin" or "isactive" or "isaktif" or "ispasif" or "ispassive");

    private static bool Ad(List<string> parcalar) =>
        parcalar.Any(p => p is "title" or "unvan" or "name" or "isim" or "ad" or "adi" or "soyad" or "soyadi"
            or "firma" or "sirket" or "musteri" or "customer" or "yukleyici" or "alici" or "gonderici" or "gonderen"
            or "consignee" or "shipper" or "carrier" or "nakliyeci" or "acente" or "kisi" or "contact");

    private static bool Yer(List<string> parcalar) =>
        parcalar.Any(p => p is "adres" or "adresi" or "address" or "yer" or "yeri" or "lokasyon" or "location"
            or "sehir" or "il" or "ilce" or "ulke" or "country" or "city" or "town" or "liman" or "port"
            or "depo" or "warehouse" or "varis" or "varisi" or "cikis" or "cikisi" or "teslim" or "teslimat"
            or "destination" or "origin" or "bolge" or "district" or "state" or "province" or "mahalle"
            or "sokak");

    private static bool Durum(List<string> parcalar) =>
        parcalar.Any(p => p is "status" or "durum" or "statu" or "asama" or "hal");

    private static bool UzunYazi(List<string> parcalar) =>
        parcalar.Any(p => p is "aciklama" or "aciklamasi" or "description" or "desc" or "detay" or "detail"
            or "not" or "note" or "notes" or "notu" or "yorum" or "comment" or "bilgi" or "memo");

    private static List<string> Parcalar(string ad)
    {
        var parcalar = new List<string>();
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < ad.Length; i++)
        {
            var c = ad[i];
            var camel = i > 0 && char.IsUpper(c)
                && (char.IsLower(ad[i - 1])
                    || (i + 1 < ad.Length && char.IsLower(ad[i + 1]) && sb.Length > 0 && char.IsUpper(sb[^1])));
            if (!char.IsLetterOrDigit(c) || camel)
            {
                Ekle(parcalar, sb);
                if (!char.IsLetterOrDigit(c))
                    continue;
            }

            sb.Append(c);
        }

        Ekle(parcalar, sb);
        return parcalar;
    }

    private static void Ekle(List<string> parcalar, System.Text.StringBuilder sb)
    {
        if (sb.Length == 0)
            return;
        parcalar.Add(Katla(sb.ToString()));
        sb.Clear();
    }

    private static string Katla(string metin)
    {
        var sb = new System.Text.StringBuilder(metin.Length);
        foreach (var c in metin)
        {
            sb.Append(c switch
            {
                'ş' or 'Ş' => 's',
                'ı' or 'İ' or 'I' => 'i',
                'ğ' or 'Ğ' => 'g',
                'ü' or 'Ü' => 'u',
                'ö' or 'Ö' => 'o',
                'ç' or 'Ç' => 'c',
                _ => char.ToLowerInvariant(c)
            });
        }

        return sb.ToString();
    }
}
