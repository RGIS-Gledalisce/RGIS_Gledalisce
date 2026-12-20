using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Models
{
    public class VrstaDvorane
    {
        [Key]
        public int Id { get; set; }

        public string Dvorana { get; set; } = "";

        public int StevilkaVrste { get; set; }

        public int SteviloSedezev { get; set; }

        public string Kategorija { get; set; } = "Parter";
    }
}
