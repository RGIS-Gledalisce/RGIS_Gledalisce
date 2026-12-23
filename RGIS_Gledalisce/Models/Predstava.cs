using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Models
{
    public class Predstava
    {
        [Key]
        public int Id { get; set; }

        public string Ime { get; set; } = "";

        public string Opis { get; set; } = "";

        public string Zanr { get; set; } = "";

        public string Reziser { get; set; } = "";

        public int Dolzina { get; set; } = 0; // Minute

        public decimal? Cena { get; set; }

        public DateTime Zacetek { get; set; } = new DateTime(); // "2026-12-15T19:30:00"

        public bool Aktivna { get; set; } = true;
    }
}
