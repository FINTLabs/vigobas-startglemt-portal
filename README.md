# vigobas-startglemt-portal


## Description
Portal for activation of user accounts with forgot-password feature.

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
```

Dette kjører tester for flytautorisasjon, utløp, engangsbruk og forsøksgrenser, og starter deretter IIS Express for HTTP-tester av de tre brukerflytene. GitHub Actions kjører det samme oppsettet og sjekker NuGet-pakkene før Release publiseres.

## Før produksjonssetting

Lag en lokal Release-pakke for IIS fra prosjektmappen:

```powershell
./tools/Start-LocalPortal.ps1 -Publish
```

Kommandoen skriver ut stien til en publiseringsmappe og en ZIP-fil under `.local`. Den bruker `Web.config` fra prosjektet som mal. Bruk oppgraderingsveiledningen nedenfor for å overføre installasjonens innstillinger før utrulling.

Ved oppgradering av en eksisterende IIS-installasjon, følg [oppgraderingsveiledningen](doc.md#oppgradering-av-en-eksisterende-installasjon) for lokal logo, `Web.config` og tilbakeføring.

- Verifiser HTTPS helt fram til IIS, at produksjonscookies får `Secure`, og at WCF-forbindelsene autentiserer tjenesten og beskytter trafikken. Kontroller aktivering, SMS og passordbytte med testkontoer mot et eget IDM-/AD-testmiljø.
- Bekreft at IDM håndhever utløp og engangsbruk for kodene. Portalens forsøksgrenser deles mellom sesjoner i én IIS-prosess og nullstilles når prosessen starter på nytt. For flere arbeidere eller instanser må dere håndheve grensene sentralt i IDM, i gatewayen eller med et delt lager.
- Kontroller at IIS-identiteten har skrivetilgang til det konfigurerte NLog-målet, og at driftsvarsling følger den nye loggen. Oppdater plasseringen i `UserITAccessPortal/NLog.config` ved behov.

## Change log
Version | Description
------- | -------------
1.7.0   | Updated nuGet-packagesand  .NetFramework version

## Change log
Version | Description
------- | -------------
1.8.0   | Updated nuGet-packages
--#--	| Added Captcha feature. Can be set in web.config under appSettings
```

<appSettings>
...
...
	<add key="UseCaptchaActivateUser" value="true" />
	<add key="UseCaptchaForgottenUserName" value="true" />
	<add key="UseCaptchaForgottenPassword" value="true" />
...
...

```
## Change log
Version | Description
------- | -------------
1.8.1   | Return to first page of Forgot Password pages if wrong code is entered, to prevent unlimited retries
