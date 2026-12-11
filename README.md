# VigoBAS start- og glemtportal

Portalen lar elever og ansatte aktivere brukerkontoen sin, tilbakestille passord og få tilsendt brukernavn.

## Kjør lokalt på Windows

Du trenger .NET Framework 4.8.1, IIS Express 10, nyere `nuget.exe` og enten MSBuild fra Visual Studio med webverktøy eller en .NET SDK. Skriptet kan også bruke SDK-en som følger med Rider. Det gjenoppretter pakkene og bygger en egen kopi i `.local` med demo-IDM. Demoen er tilgjengelig på [localhost:64357](http://localhost:64357) mens skriptet kjører. Avslutt med Ctrl+C.

```powershell
./tools/Start-LocalPortal.ps1
```

Ved behov tar skriptet imot `-NuGetPath`, `-IisExpressPath`, `-DotNetPath` og `-Port`.

| Felt | Demoverdi |
| --- | --- |
| Brukernavn | `demo` |
| Telefonnummer | `99999999` |
| Fødselsnummer | `00000000000` |
| Aktiveringskode | `123456` |
| Engangskode etter forespørsel om passordbytte | `654321` |
| Eksempel på gyldig passord | `DemoPassord-26` |

Demoen simulerer SMS, samtykke og passordbytte i en Debug-versjon. Skriptet fjerner WCF-endepunktene i den lokale konfigurasjonen. Release-bygget kan ikke aktivere demoen.

CAPTCHA er av som standard i demoen. Bruk `./tools/Start-LocalPortal.ps1 -EnableCaptcha` for å vise den på startskjemaene for aktivering, glemt passord og glemt brukernavn. Skriv inn tegnene i bildet. Demokodene i tabellen brukes fortsatt på sine egne steg.

I en IIS-installasjon styres CAPTCHA per flyt med `UseCaptchaActivateUser`, `UseCaptchaForgottenPassword` og `UseCaptchaForgottenUserName` i `appSettings` i den aktive `Web.config`. Alle tre står til `true` i den medfølgende konfigurasjonen.

## Kjør tester

```powershell
./tools/Start-LocalPortal.ps1 -Test
./tools/Start-LocalPortal.ps1 -Test -EnableCaptcha
```

Standardtesten dekker flytautorisasjon, utløp, engangsbruk, forsøksgrenser og de tre brukerflytene via HTTP. Varianten med `-EnableCaptcha` sjekker at startskjemaene viser feilmelding og nytt bilde ved feil CAPTCHA. GitHub Actions kjører standardtesten og sjekker NuGet-pakkene før Release-pakken bygges.

## Publisering til IIS

Lag en lokal Release-pakke for IIS fra prosjektmappen:

```powershell
./tools/Start-LocalPortal.ps1 -Publish
```

Kommandoen lager en publiseringsmappe og en ZIP-fil under `.local` med prosjektets `Web.config` som utgangspunkt.

Følg oppgraderingsveiledningen for å overføre installasjonens innstillinger og lokale logo, teste og eventuelt rulle tilbake. [Oppgraderingsveiledning](doc.md#oppgradering-av-en-eksisterende-installasjon)

- Verifiser HTTPS helt fram til IIS, at produksjonscookies får `Secure`, og at WCF-forbindelsene autentiserer tjenesten og beskytter trafikken. Kontroller aktivering, SMS og passordbytte med testkontoer mot et eget IDM-/AD-testmiljø.
- Bekreft at IDM håndhever utløp og engangsbruk for kodene. Portalens forsøksgrenser deles mellom sesjoner i én IIS-prosess og nullstilles når prosessen starter på nytt. For flere arbeidere eller instanser må dere håndheve grensene sentralt i IDM, i gatewayen eller med et delt lager.
- Kontroller at IIS-identiteten har skrivetilgang til det konfigurerte NLog-målet, og at driftsvarsling følger den nye loggen. Oppdater plasseringen i `UserITAccessPortal/NLog.config` ved behov.

## Endringslogg

### 1.8.2

- Oppgradert til .NET Framework 4.8.1. Oppdatert blant annet OWIN, Newtonsoft.Json, NLog, Bootstrap og jQuery Validation. Fjernet `log4net` og ubrukte avhengigheter.
- Bundet passordbytte til riktig konto, flyt og steg. Fjernet passord og engangskoder fra sesjonen, lagt til forsøksgrenser på tvers av sesjoner i samme IIS-prosess og sikret informasjonskapslene for HTTPS.
- Rettet CAPTCHA-bilder og feilhåndtering, UTF-8 for norske tegn og feilen der hovedskjemaet og «Avbryt» kunne få ulike sikkerhetstokener.
- Forbedret responsiv plassering, toppmeny, knapper og avkrysningsbokser. Lagt til «Avbryt», «Avslutt» og et øyeikon som viser passordet mens knappen holdes inne. Rettet font- og ikonbaner.
- Beholdt støtte for lokal `Content/images/company-logo.png`, med en medfølgende SVG-logo som standard.
- Lagt til lokal demo, automatiserte tester, NuGet Audit i GitHub Actions og et skript som lager en Release-pakke for IIS. Dokumentert hvordan eksisterende IIS-installasjoner oppgraderes.

### 1.8.1

- Endret flyten ved feil engangskode for å begrense gjentatte forsøk på passordgjenoppretting.

### 1.8.0

- Oppdatert NuGet-pakker og lagt til valgfri CAPTCHA for de tre brukerflytene.

### 1.7.0

- Oppdatert NuGet-pakker og .NET Framework-versjonen.
