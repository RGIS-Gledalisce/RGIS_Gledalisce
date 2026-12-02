using System.ComponentModel.DataAnnotations;

namespace RGIS_Gledalisce.Models
{
    public class ZasedenSedez
    {
        [Key]
        public int Id { get; set; }

        public int TerminId { get; set; }

        public int Vrsta { get; set; }

        public int Sedez { get; set; }
    }
}