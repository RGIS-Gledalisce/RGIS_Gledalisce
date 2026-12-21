using System.Collections.Concurrent;

namespace RGIS_Gledalisce.Utils
{
    public class ObvestilniPredal(TimeProvider ura)
    {
        public record Sporocilo(
            string Prejemnik,
            int TerminId,
            string Zadeva,
            string Besedilo,
            DateTime StariZacetek,
            DateTime? NoviZacetek,
            bool Odpovedan,
            DateTimeOffset Poslano);

        private readonly ConcurrentDictionary<string, ConcurrentQueue<Sporocilo>> predali = new();

        public void Poslji(string email, int terminId, string predstava,
            DateTime stariZacetek, DateTime? noviZacetek)
        {
            string prejemnik = email.Trim().ToLowerInvariant();
            bool odpovedan = noviZacetek == null;

            string zadeva = odpovedan
                ? "Odpoved termina"
                : "Sprememba termina";

            string besedilo = odpovedan
                ? $"Termin predstave {predstava} dne {stariZacetek:dd.MM.yyyy HH:mm} je odpovedan."
                : $"Termin predstave {predstava} je prestavljen z {stariZacetek:dd.MM.yyyy HH:mm} na {noviZacetek:dd.MM.yyyy HH:mm}.";

            var sporocilo = new Sporocilo(
                prejemnik, terminId, zadeva, besedilo,
                stariZacetek, noviZacetek, odpovedan, ura.GetUtcNow());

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