namespace RGIS_Gledalisce.Models
{
    public class Predstava
    {
        public int Id { get; set; }

        public string Ime { get; set; } = "";

        public string Opis { get; set; } = "";

        public string Zanr { get; set; } = "";

        public string Reziser { get; set; } = "";

        public int Dolzina { get; set; } = 0;

        public DateTime Zacetek { get; set; } = new DateTime();

        public bool Aktivna { get; set; } = true;
    }
}