<div align="center">

# Gledališče Lipa

**Od izbire predstave do vstopnice s kodo QR**

[![Preverjanja na veji develop](https://github.com/RGIS-Gledalisce/RGIS_Gledalisce/actions/workflows/docker-build.yml/badge.svg?branch=develop)](https://github.com/RGIS-Gledalisce/RGIS_Gledalisce/actions/workflows/docker-build.yml?query=branch%3Adevelop)

[Izbira sedežev](#izbira-sedežev) · [Lokalni zagon](#lokalni-zagon) · [Testiranje](#testiranje)

</div>

Gledališče Lipa je **REST API za manjše mestno gledališče**. Obiskovalci lahko poiščejo predstavo, rezervirajo sedeže in po simuliranem plačilu prenesejo vstopnice. Osebje ureja spored in cene ter ob vhodu preverja veljavnost vstopnic.

![Repertoar Gledališča Lipa z iskalnikom, filtrom po žanru in predstavami Hamlet, Matiček se ženi ter Odiseja](docs/images/repertoar.png)

> Oba posnetka prikazujeta samostojen prototip uporabniškega vmesnika z vzorčnimi podatki. Prototip deluje brez povezave z API-jem. Navodila spodaj zaženejo zaledni del sistema.

## Izbira sedežev

Za **Hamleta** sta v tretji vrsti parterja izbrana sedeža 8 in 9. Redna vstopnica stane 20 €, študentska z 20-odstotnim popustom pa 16 €. Obiskovalec tako že pred rezervacijo vidi skupno ceno **36 €**.

![Načrt velike dvorane z izbranima sedežema v parterju ter izračunom cene redne in študentske vstopnice](docs/images/dvorana.png)

| Korak | Kaj omogoča sistem |
| --- | --- |
| **Spored** | Iskanje po naslovu, filtriranje po žanru in pregled terminov posamezne predstave. |
| **Rezervacija** | Pregled zasedenosti dvorane, izbira vrste vstopnice za vsak sedež in začasna rezervacija za 10 minut. |
| **Nakup** | Urejanje košarice, simulacija plačila in potrditev nakupa. |
| **Vstop** | Pregled kupljenih vstopnic, prenos vstopnice v obliki PDF ali kode QR v obliki PNG ter preverjanje kode ob vhodu. |

Obiskovalci lahko tudi uredijo svoj profil in ponastavijo pozabljeno geslo. Ko osebje prestavi ali odpove termin, sistem pripravi obvestilo za kupce vstopnic.

## Lokalni zagon

API je napisan v **C#** z **ASP.NET Core 10**. Za dostop do podatkovne baze **SQLite** uporablja **Entity Framework Core**.

Potrebuješ **.NET 10 SDK**, orodje **dotnet-ef 10** in zaupanja vredno razvojno potrdilo HTTPS. V korenski mapi repozitorija odpri PowerShell.

<details>
<summary>Prva namestitev orodja in razvojnega potrdila v Windows</summary>

```powershell
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet dev-certs https --trust
```

</details>

```powershell
dotnet restore RGIS_Gledalisce.slnx
cd RGIS_Gledalisce
dotnet ef database update
dotnet run --launch-profile https
```

Ko se strežnik zažene, odpri [seznam predstav](https://localhost:7228/api/predstava) ali [opis API-ja v formatu OpenAPI](https://localhost:7228/openapi/v1.json). Pri novi bazi je seznam predstav prazen.

### Izbrane poti API-ja

| Zahteva | Rezultat |
| --- | --- |
| `GET /api/predstava/iskanje?naslov=Hamlet` | Predstave, ki ustrezajo iskalnemu nizu |
| `GET /api/termin/{id}/dvorana` | Razpored in zasedenost sedežev za izbrani termin |
| `GET /api/karte/moje` | Vstopnice prijavljenega obiskovalca |
| `GET /api/karte/{id}/pdf` | Prenos kupljene vstopnice s kodo QR |

## Testiranje

**MSTest** lahko zaženeš iz korenske mape repozitorija.

```powershell
dotnet test RGIS_Gledalisce.Tests/RGIS_Gledalisce.Tests.csproj
```

Za **funkcijske teste** uvozi [zbirko Postman](postman/RGIS_Gledalisce_API.postman_collection.json). Uporabi ločeno testno bazo, saj zbirka ustvarja, spreminja in briše podatke. Potrebuješ testna računa `test@example.com` (uporabnik) in `admin@example.com` (administrator) ter spremenljivke `base_url`, `user_password`, `admin_password` in `predal_kljuc`. Pri pripravi okolja si pomagaj z [navodili za testni predal](postman/PonastavitevGesla.md) in [postopkom v GitHub Actions](.github/workflows/docker-build.yml).

Ob spremembah na vejah `develop` in `main` GitHub Actions zažene teste .NET ter zbirko Postman z Newmanom. Po uspešnih testih zgradi sliko Docker. Objava v Microsoft Azure se izvede samo z veje `main`.
