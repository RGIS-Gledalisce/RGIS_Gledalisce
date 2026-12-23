using System.Globalization;
using System.Text;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Utils
{
    // 28 Potrditev nakupa: povzetek nakupa za prikaz na zaslonu in v e-posti
    public static class PotrditevNakupa
    {
        private static readonly CultureInfo slovensko = new("sl-SI");

        public static string StevilkaNakupa(Nakup nakup)
        {
            return $"N-{nakup.DatumNakupa:yyyyMMdd}-{nakup.Id:D6}";
        }

        public static object Povzetek(Nakup nakup)
        {
            return new
            {
                NakupId = nakup.Id,
                StevilkaNakupa = StevilkaNakupa(nakup),
                nakup.DatumNakupa,
                nakup.Skupaj,
                SteviloKart = nakup.Karte.Count,
                Karte = nakup.Karte
                    .OrderBy(k => k.Zacetek)
                    .ThenBy(k => k.Vrsta)
                    .ThenBy(k => k.Sedez)
                    .Select(k => new
                    {
                        k.Id,
                        k.TerminId,
                        Predstava = k.ImePredstave,
                        k.Zacetek,
                        Datum = k.Zacetek.ToString("yyyy-MM-dd"),
                        Ura = k.Zacetek.ToString("HH:mm"),
                        k.Dvorana,
                        k.Vrsta,
                        k.Sedez,
                        k.VrstaKarte,
                        k.Cena
                    })
            };
        }

        public static string Zadeva(Nakup nakup)
        {
            return $"Potrditev nakupa {StevilkaNakupa(nakup)} - Gledalisce Lipa";
        }

        public static string Besedilo(Nakup nakup)
        {
            var besedilo = new StringBuilder();

            besedilo.AppendLine("Hvala za nakup v Gledaliscu Lipa.");
            besedilo.AppendLine();
            besedilo.AppendLine($"Stevilka nakupa: {StevilkaNakupa(nakup)}");
            besedilo.AppendLine($"Datum nakupa: {nakup.DatumNakupa.ToString("d. M. yyyy HH:mm", slovensko)}");
            besedilo.AppendLine();

            foreach (var predstava in nakup.Karte
                .OrderBy(k => k.Zacetek)
                .GroupBy(k => new { k.ImePredstave, k.Zacetek, k.Dvorana }))
            {
                besedilo.AppendLine(
                    $"{predstava.Key.ImePredstave}, " +
                    $"{predstava.Key.Zacetek.ToString("d. M. yyyy 'ob' HH:mm", slovensko)}, " +
                    predstava.Key.Dvorana);

                foreach (var karta in predstava
                    .OrderBy(k => k.Vrsta)
                    .ThenBy(k => k.Sedez))
                {
                    besedilo.AppendLine(
                        $"  vrsta {karta.Vrsta}, sedez {karta.Sedez} - " +
                        $"{karta.VrstaKarte}, {karta.Cena.ToString("0.00", slovensko)} EUR");
                }
            }

            besedilo.AppendLine();
            besedilo.AppendLine($"Skupaj: {nakup.Skupaj.ToString("0.00", slovensko)} EUR");

            return besedilo.ToString();
        }
    }
}
