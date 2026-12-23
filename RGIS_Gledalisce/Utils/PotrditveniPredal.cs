using System.Collections.Concurrent;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Utils
{
    // Simulacija posiljanja potrditvenih e-sporocil o nakupu.
    // Sporocila se hranijo v pomnilniku in jih lahko testi preberejo.
    public class PotrditveniPredal(TimeProvider ura)
    {
        public record Sporocilo(
            string Prejemnik,
            string Zadeva,
            string Besedilo,
            int NakupId,
            string StevilkaNakupa,
            DateTimeOffset Poslano);

        private readonly ConcurrentDictionary<string, ConcurrentQueue<Sporocilo>> predali = new();

        public void Poslji(string email, Nakup nakup)
        {
            string prejemnik = email.Trim().ToLowerInvariant();

            var sporocilo = new Sporocilo(
                prejemnik,
                PotrditevNakupa.Zadeva(nakup),
                PotrditevNakupa.Besedilo(nakup),
                nakup.Id,
                PotrditevNakupa.StevilkaNakupa(nakup),
                ura.GetUtcNow());

            predali.GetOrAdd(prejemnik, _ => new ConcurrentQueue<Sporocilo>())
                .Enqueue(sporocilo);
        }

        public IReadOnlyList<Sporocilo> Preberi(string email)
        {
            return predali.TryGetValue(email.Trim().ToLowerInvariant(), out var sporocila)
                ? sporocila.ToList()
                : [];
        }
    }
}
