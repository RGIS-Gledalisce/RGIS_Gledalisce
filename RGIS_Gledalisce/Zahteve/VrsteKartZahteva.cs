namespace RGIS_Gledalisce.Zahteve
{
    public class KartaZahteva : SedezZahteva
    {
        public string? VrstaKarte { get; set; }
    }

    public class VrsteKartZahteva
    {
        public List<KartaZahteva> Sedezi { get; set; } = new();
    }
}
