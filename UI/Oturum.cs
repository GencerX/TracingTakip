using Domain;

namespace UI;

public sealed class Oturum
{
    public GirisOturumu? Aktif { get; set; }
    public bool Acik => Aktif is not null;
}
