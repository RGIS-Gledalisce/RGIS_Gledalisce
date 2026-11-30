using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Zahteve
{
    public class TerminZahteva
    {
        [Range(1, int.MaxValue)]
        public int PredstavaId { get; set; }

        [Required]
        public DateTime? Zacetek { get; set; }
    }
}