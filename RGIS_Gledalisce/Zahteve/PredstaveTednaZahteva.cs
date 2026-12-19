using System.ComponentModel.DataAnnotations;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Zahteve
{
    public class PredstaveTednaZahteva
    {
        [Required]
        public required Predstava Predstava {  get; set; }

        public int Ogledi { get; set; } = 0;
    }
}
