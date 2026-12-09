using System.Resources;
using Syncfusion.Blazor;

namespace UI;

public sealed class SyncfusionYerel : ISyncfusionStringLocalizer
{
    private static readonly ResourceManager Varsayilan = new(
        "Syncfusion.Blazor.Core.SfResources",
        typeof(ISyncfusionStringLocalizer).Assembly);

    public ResourceManager ResourceManager { get; } = new("UI.SfResources", typeof(SyncfusionYerel).Assembly);

    public string GetText(string key)
    {
        var metin = ResourceManager.GetString(key);
        if (!string.IsNullOrEmpty(metin))
            return metin;
        return Varsayilan.GetString(key) ?? key;
    }
}
