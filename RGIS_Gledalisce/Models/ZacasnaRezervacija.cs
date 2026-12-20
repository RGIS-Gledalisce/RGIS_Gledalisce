using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Models
{
    public class ZacasnaRezervacija
    {
        // Koliko casa so izbrani sedezi zadrzani med nakupom
        public const int TrajanjeMinut = 10;

        [Key]
        public int Id { get; set; }

        public int TerminId { get; set; }

        public int UporabnikId { get; set; }

        public int Vrsta { get; set; }

        public int Sedez { get; set; }

        public string VrstaKarte { get; set; } = "redna";

        public DateTime PotekaOb { get; set; }
    }
}
