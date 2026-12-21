using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Models
{
    public class Nakup
    {
        [Key]
        public int Id { get; set; }

        public int? UporabnikId { get; set; }

        public DateTime DatumNakupa { get; set; }

        public decimal Skupaj { get; set; }

        public List<KupljenaKarta> Karte { get; set; } = new();
    }
}