using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Models
{
    public class KupljenaKarta
    {
        [Key]
        public int Id { get; set; }

        public int NakupId { get; set; }

        public int? TerminId { get; set; }

        public string ImePredstave { get; set; } = "";

        public DateTime Zacetek { get; set; }

        public string Dvorana { get; set; } = "";

        public int Vrsta { get; set; }

        public int Sedez { get; set; }

        public string VrstaKarte { get; set; } = "redna";

        public decimal Cena { get; set; }

        // 29 E-karta: unikatna koda, zapisana v QR kodi karte
        public string Koda { get; set; } = NovaKoda();

        // 40 Preverjanje karte: cas vstopa (null = karta se ni bila uporabljena)
        public DateTime? UporabljenaOb { get; set; }

        // Preklicana karta ni vec veljavna za vstop
        public bool Preklicana { get; set; } = false;

        public static string NovaKoda()
        {
            return Convert.ToHexString(
                System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
        }
    }
}