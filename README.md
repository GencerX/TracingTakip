# TracingTakip

.NET 10 Blazor Web App, Interactive Server. Visual Studio çözümü `TracingTakip.sln` üç projeden oluşur. Başlangıç projesi UI'dır (yeşil çalıştır düğmesi). Giriş, giriş tablosundaki `customercode` ile yapılır; şirket adı istenmez.

- **Domain** — şema, satır ve oturum. Ayrı DTO yok; ekran tablonun kolonlarını gösterir.
- **Infrastructure** — `Microsoft.Data.SqlClient` ile doğrudan SQL. Depo (repository) katmanı yok. Giriş `WHERE customercode = @kod` ve şifrenin tablodaki değeriyle birebir karşılaştırılmasıdır.
- **UI** — Blazor. Hareketler ve kullanıcılar Syncfusion ızgarasındadır. Izgara sayfanın kalanını doldurur; sayfalama görünür alanın altında durur. Kolon genişliği `Tracing_History` ve `Tracing_Customer_Info` alanına göredir: kısa kodlar dar, ad, yer ve durum daha geniştir. Kaydırma ızgaranın içindedir; satır yüksekliği metinle büyür.

Bağlantı dizesi depoya yazılmaz. Şunlardan biri yeter; `UI/connection.local.txt` varsa o kullanılır:

1. `UI/connection.local.txt` (gitignore) — tek satır bağlantı dizesi
2. `dotnet user-secrets set "ConnectionStrings:TracingTakip" --project UI`
3. Ortam değişkeni `ConnectionStrings__TracingTakip`

```bash
dotnet run --project UI
```
