using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Models
{
    public class Termin
    {
        [Key]
        public int Id { get; set; }

        public int PredstavaId { get; set; }

        public DateTime Zacetek { get; set; }

        public string Dvorana { get; set; } = "";
    }
}