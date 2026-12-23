using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Utils
{
    // Simulacija pošiljanja e-pošte za eno instanco testne aplikacije.
    public class TestniPredal(IMemoryCache predpomnilnik, TimeProvider ura)
    {
        private readonly object zaklep = new();
        private static readonly TimeSpan veljavnost = TimeSpan.FromMinutes(10);

        private record Sporocilo(int UporabnikId, string GesloHash, string Koda, DateTimeOffset Poslano)
        {
            public int Poskusi { get; set; }
        }

        public void Poslji(Uporabnik uporabnik)
        {
            lock (zaklep)
            {
                var prejsnje = predpomnilnik.Get<Sporocilo>(uporabnik.Email);
                var zdaj = ura.GetUtcNow();
                if (prejsnje != null && zdaj - prejsnje.Poslano < TimeSpan.FromMinutes(1))
                {
                    return;
                }

                string koda = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                var novo = new Sporocilo(uporabnik.Id, uporabnik.GesloHash, koda, zdaj);
                predpomnilnik.Set(uporabnik.Email, novo, veljavnost);
            }
        }

        public string? Preberi(string email)
        {
            return predpomnilnik.Get<Sporocilo>(email)?.Koda;
        }

        public bool Porabi(Uporabnik uporabnik, string koda)
        {
            lock (zaklep)
            {
                var sporocilo = predpomnilnik.Get<Sporocilo>(uporabnik.Email);
                if (sporocilo == null || sporocilo.UporabnikId != uporabnik.Id ||
                    sporocilo.GesloHash != uporabnik.GesloHash ||
                    ura.GetUtcNow() - sporocilo.Poslano >= veljavnost ||
                    sporocilo.Poskusi >= 5)
                {
                    return false;
                }

                sporocilo.Poskusi++;
                if (sporocilo.Koda != koda)
                {
                    return false;
                }

                predpomnilnik.Remove(uporabnik.Email);
                return true;
            }
        }
    }
}
