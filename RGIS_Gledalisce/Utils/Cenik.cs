namespace RGIS_Gledalisce.Utils
{
    public static class Cenik
    {
        public static (decimal Popust, string? Pogoj)? PopustZaKarto(string vrstaKarte)
        {
            return vrstaKarte switch
            {
                "redna" => (0m, null),
                "otroška" => (50m, "Ob vstopu pokažite dokazilo o starosti otroka."),
                "študentska" => (20m, "Ob vstopu pokažite veljavno študentsko izkaznico."),
                "upokojenska" => (20m, "Ob vstopu pokažite dokazilo o statusu upokojenca."),
                _ => null
            };
        }

        public static decimal? CenaSedeza(decimal? osnovnaCena, string kategorija)
        {
            if (osnovnaCena == null)
            {
                return null;
            }

            decimal cena = kategorija switch
            {
                "VIP" => osnovnaCena.Value * 1.30m,
                "Parter" => osnovnaCena.Value,
                "Balkon" => osnovnaCena.Value * 0.85m,
                _ => throw new ArgumentException("Neznana kategorija sedeža.", nameof(kategorija))
            };

            return Math.Round(cena, 2, MidpointRounding.AwayFromZero);
        }
    }
}
