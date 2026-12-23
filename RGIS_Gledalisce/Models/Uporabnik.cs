namespace RGIS_Gledalisce.Models
{
    public class Uporabnik
    {
        public int Id { get; set; }

        public string Ime { get; set; } = string.Empty;

        public string Priimek { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string GesloHash { get; set; } = string.Empty;

        public string Vloga { get; set; } = "Uporabnik";

        public bool Aktiven { get; set; } = true;

        // Po spremembi gesla stari prijavni piškotki ne veljajo več.
        public string VerzijaGesla()
        {
            var podatki = System.Text.Encoding.UTF8.GetBytes(GesloHash);
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(podatki));
        }
    }
}
