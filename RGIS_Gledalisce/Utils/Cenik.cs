namespace RGIS_Gledalisce.Utils
{
    public static class Cenik
    {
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
