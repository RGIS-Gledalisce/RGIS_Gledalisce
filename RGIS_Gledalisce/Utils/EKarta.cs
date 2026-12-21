using System.Globalization;
using System.Text;
using QRCoder;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Utils
{
    // 29 E-karta: karta v obliki PDF z unikatno QR kodo.
    // PDF je zapisan rocno s standardno pisavo Helvetica, zato ne potrebuje
    // dodatnih knjiznic ali pisav na strezniku (deluje tudi v Dockerju).
    public static class EKarta
    {
        private static readonly CultureInfo slovensko = new("sl-SI");

        // Matrika QR kode z mirno cono; true pomeni temen modul.
        public static bool[,] QrMatrika(string koda)
        {
            using var generator = new QRCodeGenerator();
            using var podatki = generator.CreateQrCode(koda, QRCodeGenerator.ECCLevel.M);

            int velikost = podatki.ModuleMatrix.Count;
            var matrika = new bool[velikost, velikost];

            for (int y = 0; y < velikost; y++)
            {
                for (int x = 0; x < velikost; x++)
                {
                    matrika[y, x] = podatki.ModuleMatrix[y][x];
                }
            }

            return matrika;
        }

        public static byte[] QrPng(string koda)
        {
            using var generator = new QRCodeGenerator();
            using var podatki = generator.CreateQrCode(koda, QRCodeGenerator.ECCLevel.M);

            return new PngByteQRCode(podatki).GetGraphic(10);
        }

        public static byte[] Pdf(KupljenaKarta karta, Nakup nakup)
        {
            var vsebina = new StringBuilder();

            // Okvir karte
            vsebina.AppendLine("0.15 0.15 0.15 RG 1.5 w 40 300 515 500 re S");

            // Naslov
            Besedilo(vsebina, "F2", 22, 60, 760, "GLEDALIŠČE LIPA");
            Besedilo(vsebina, "F1", 12, 60, 740, "E-karta za vstop v dvorano");
            vsebina.AppendLine("0.6 0.6 0.6 RG 0.75 w 60 728 m 535 728 l S");

            // Podatki o predstavi
            Besedilo(vsebina, "F2", 18, 60, 696, karta.ImePredstave);

            int y = 664;
            foreach (var (oznaka, vrednost) in new[]
            {
                ("Datum", karta.Zacetek.ToString("d. M. yyyy", slovensko)),
                ("Ura", karta.Zacetek.ToString("HH:mm")),
                ("Dvorana", karta.Dvorana),
                ("Vrsta", karta.Vrsta.ToString()),
                ("Sedež", karta.Sedez.ToString()),
                ("Vrsta karte", karta.VrstaKarte),
                ("Cena", karta.Cena.ToString("0.00", slovensko) + " EUR"),
                ("Številka nakupa", PotrditevNakupa.StevilkaNakupa(nakup))
            })
            {
                Besedilo(vsebina, "F1", 12, 60, y, oznaka + ":");
                Besedilo(vsebina, "F2", 12, 160, y, vrednost);
                y -= 22;
            }

            // QR koda (desno), velikost 170 pt
            var matrika = QrMatrika(karta.Koda);
            int moduli = matrika.GetLength(0);
            double modul = 170.0 / moduli;
            double qrX = 365, qrY = 490;

            vsebina.AppendLine("0 0 0 rg");

            for (int vrstica = 0; vrstica < moduli; vrstica++)
            {
                for (int stolpec = 0; stolpec < moduli; stolpec++)
                {
                    if (!matrika[vrstica, stolpec])
                    {
                        continue;
                    }

                    double x = qrX + stolpec * modul;
                    double yModul = qrY + (moduli - 1 - vrstica) * modul;

                    vsebina.Append(Stevilo(x)).Append(' ')
                        .Append(Stevilo(yModul)).Append(' ')
                        .Append(Stevilo(modul)).Append(' ')
                        .Append(Stevilo(modul)).AppendLine(" re");
                }
            }

            vsebina.AppendLine("f");

            // Koda karte pod QR kodo
            Besedilo(vsebina, "F1", 8, 365, 476, "Koda karte:");
            Besedilo(vsebina, "F1", 8, 365, 464, karta.Koda);

            Besedilo(vsebina, "F1", 10, 60, 330,
                "Karto pokažite ob vstopu na zaslonu telefona ali natisnjeno.");
            Besedilo(vsebina, "F1", 10, 60, 316,
                "Vsaka karta velja za en vstop.");

            return ZapisiPdf(Latin(vsebina.ToString()));
        }

        private static void Besedilo(StringBuilder vsebina, string pisava, int velikost,
            int x, int y, string besedilo)
        {
            vsebina.Append("BT /").Append(pisava).Append(' ').Append(velikost)
                .Append(" Tf ").Append(x).Append(' ').Append(y).Append(" Td (")
                .Append(Ubezi(besedilo)).AppendLine(") Tj ET");
        }

        private static string Ubezi(string besedilo)
        {
            return besedilo
                .Replace("\\", "\\\\")
                .Replace("(", "\\(")
                .Replace(")", "\\)")
                .Replace("\r", " ")
                .Replace("\n", " ");
        }

        private static string Stevilo(double vrednost)
        {
            return vrednost.ToString("0.###", CultureInfo.InvariantCulture);
        }

        // Pretvori besedilo v kodiranje WinAnsi (pisava Helvetica).
        // Znaki, ki jih kodiranje nima (npr. č), se zamenjajo s podobnimi.
        private static byte[] Latin(string besedilo)
        {
            var bajti = new List<byte>(besedilo.Length);

            foreach (char znak in besedilo)
            {
                bajti.Add(znak switch
                {
                    'Š' => 0x8A,
                    'š' => 0x9A,
                    'Ž' => 0x8E,
                    'ž' => 0x9E,
                    '€' => 0x80,
                    'Č' or 'Ć' => (byte)'C',
                    'č' or 'ć' => (byte)'c',
                    'Đ' => (byte)'D',
                    'đ' => (byte)'d',
                    _ when znak < 256 => (byte)znak,
                    _ => (byte)'?'
                });
            }

            return bajti.ToArray();
        }

        private static byte[] ZapisiPdf(byte[] vsebina)
        {
            var objekti = new List<byte[]>
            {
                Ascii("<< /Type /Catalog /Pages 2 0 R >>"),
                Ascii("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
                Ascii("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] " +
                    "/Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>"),
                Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"),
                Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"),
                Zdruzi(
                    Ascii($"<< /Length {vsebina.Length} >>\nstream\n"),
                    vsebina,
                    Ascii("\nendstream"))
            };

            using var pdf = new MemoryStream();
            Pisi(pdf, Ascii("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n"));

            var odmiki = new List<long>();

            for (int i = 0; i < objekti.Count; i++)
            {
                odmiki.Add(pdf.Position);
                Pisi(pdf, Ascii($"{i + 1} 0 obj\n"));
                Pisi(pdf, objekti[i]);
                Pisi(pdf, Ascii("\nendobj\n"));
            }

            long xref = pdf.Position;
            var tabela = new StringBuilder();
            tabela.Append($"xref\n0 {objekti.Count + 1}\n0000000000 65535 f \n");

            foreach (long odmik in odmiki)
            {
                tabela.Append(odmik.ToString("D10")).Append(" 00000 n \n");
            }

            tabela.Append($"trailer\n<< /Size {objekti.Count + 1} /Root 1 0 R >>\n");
            tabela.Append($"startxref\n{xref}\n%%EOF\n");

            Pisi(pdf, Ascii(tabela.ToString()));

            return pdf.ToArray();
        }

        private static byte[] Ascii(string besedilo)
        {
            return Encoding.Latin1.GetBytes(besedilo);
        }

        private static byte[] Zdruzi(params byte[][] deli)
        {
            return deli.SelectMany(d => d).ToArray();
        }

        private static void Pisi(Stream tok, byte[] bajti)
        {
            tok.Write(bajti, 0, bajti.Length);
        }
    }
}
