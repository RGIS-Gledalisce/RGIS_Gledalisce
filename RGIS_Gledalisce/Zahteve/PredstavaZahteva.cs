using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Zahteve
{
    public class PredstavaZahteva
    {
        [Required]
        public required string Ime { get; set; }

        public string Opis { get; set; } = "";

        [Required]
        public required string Zanr { get; set; }

        public string Reziser { get; set; } = "";

        [Range(0, 1000)]
        public required int Dolzina { get; set; }

        [Required]
        public DateTime? Zacetek { get; set; }
    }
}