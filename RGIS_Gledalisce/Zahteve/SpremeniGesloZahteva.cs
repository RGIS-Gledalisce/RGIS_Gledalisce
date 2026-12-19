using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Zahteve
{
    public class SpremeniGesloZahteva
    {
        [Required(ErrorMessage = "Vnesite trenutno geslo.")]
        public string StaroGeslo { get; set; } = "";

        [Required(ErrorMessage = "Vnesite novo geslo.")]
        [MinLength(8, ErrorMessage = "Novo geslo mora imeti vsaj 8 znakov.")]
        public string NovoGeslo { get; set; } = "";
    }
}
