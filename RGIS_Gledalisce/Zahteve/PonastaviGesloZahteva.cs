using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Zahteve
{
    public class PozabljenoGesloZahteva
    {
        [Required, EmailAddress]
        public string Email { get; set; } = "";
    }

    public class PonastaviGesloZahteva : PozabljenoGesloZahteva
    {
        [Required, RegularExpression("[0-9]{6}")]
        public string Koda { get; set; } = "";

        [Required, MinLength(8)]
        public string NovoGeslo { get; set; } = "";
    }
}
