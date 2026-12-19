# Preizkus pozabljenega gesla

V razvojnem okolju aplikacija simulira e-pošto v pomnilniku. Testni predal
uporabi samo z lokalno testno bazo. Ob ponovnem zagonu se kode izbrišejo.

1. Pred zagonom v PowerShellu nastavi začasni ključ z ukazom
   `$env:TestniPredalKljuc = [guid]::NewGuid().ToString("N")`.
2. Zaženi API v okolju `Development` iz istega okna. V Postmanu nastavi
   lokalni spremenljivki `predal_kljuc` na vrednost tega ključa in
   `base_url` na naslov API-ja. Ključa ne shrani v zbirko.
3. V zbirki `RGIS_Gledalisce_API.postman_collection.json` zaženi mapo
   **Ponastavitev gesla**. Ustvari svoj testni račun in preveri obe prijavi.

Za ročni preizkus pošlji `POST /api/registracija/pozabljeno-geslo` s poljem
`email`. Kodo preberi z `GET /api/testni-predal?email=ana@example.com`
in glavo `X-Testni-Kljuc`. Uporabi naslov registriranega testnega računa.
Nato pošlji `POST /api/registracija/ponastavi-geslo` s polji `email`, `koda`
in `novoGeslo` kot nizi. Geslo mora imeti vsaj 8 znakov.

Koda velja 10 minut in dopušča največ 5 poskusov. Nova zahteva v prvi minuti
ne zamenja kode. Po uspešni ponastavitvi se prijavi z novim geslom.
GitHub Actions ob vsakem zagonu sam pripravi ključ za Newman.
