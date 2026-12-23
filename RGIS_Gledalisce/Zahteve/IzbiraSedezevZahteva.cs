namespace RGIS_Gledalisce.Zahteve
{
    public class SedezZahteva
    {
        public int Vrsta { get; set; }

        public int Sedez { get; set; }
    }

    public class IzbiraSedezevZahteva
    {
        public List<SedezZahteva> Sedezi { get; set; } = new();
    }
}