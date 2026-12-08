using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Zahteve
{
    public class PonastaviGesloZahteva
    {
        [Required]
        public string StaroGeslo { get; set; } = "";
        [Required]
        public string NovoGeslo { get; set; } = "";
    }
}
