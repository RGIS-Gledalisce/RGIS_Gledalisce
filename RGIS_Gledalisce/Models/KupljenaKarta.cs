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
    }
}