# Start- og glemtportal  

Start- og glemtportalen er en portal for aktivering av brukerkontoer, gjenoppretting av passord og utsending av brukernavn.

Portalen bruker ASP.NET MVC 5 og tjenestene ActivationCodes og Profiles i IDMServices.

## Oppgradering av en eksisterende installasjon

1. **Ta sikkerhetskopi før oppgradering.** Behold den eksisterende portal-mappen, inkludert `Web.config`, eventuelle filer som konfigurasjonen peker til via `configSource` eller `file`, lokal logo, lokalt tilpassede filer og loggoppsettet. Noter fysisk sti, app-poolens identitet og HTTPS-bindingene i IIS. Bekreft at serveren kan kjøre .NET Framework 4.8.1.
2. **Pakk ut den nye Release-pakken i en separat mappe.** Bruk den medfølgende `Web.config` som utgangspunkt. Sammenlign med den aktive konfigurasjonen og overfør lokale verdier etter tabellen. Ta med egne konfigurasjonsfiler som fortsatt brukes, og sørg for at eventuelle beskyttede konfigurasjonsseksjoner kan leses med app-poolens identitet på målserveren.
3. **Kopier den lokale logoen** til `Content/images/company-logo.png` i den nye mappen. Portalen velger denne filen hvis den finnes. Ellers vises den medfølgende SVG-logoen. Det trengs ingen CSS-endring eller ny kompilering.
4. **Test før du bytter fysisk sti i IIS.** Sjekk logo, norske tegn og loggskriving, og kjør aktivering, glemt passord og glemt brukernavn over HTTPS med testkontoer mot riktig IDM-miljø. Kontroller at IIS oppfatter forespørselen som HTTPS også hvis dere bruker en proxy. Test de stegene som er slått på for elever og ansatte.
5. **Bytt fysisk sti i IIS og behold gammel mappe for tilbakeføring.** Brukere som er midt i aktivering eller passordgjenoppretting må starte flyten på nytt. Ved tilbakeføring peker du IIS tilbake på den gamle mappen med dens konfigurasjon. Passordendringer som allerede er gjort i AD består.

| Lokalt oppsett | Slik overfører du det |
| --- | --- |
| `appSettings` | Overfør lokale verdier per nøkkel, blant annet `OrgName`, `UseCaptchaActivateUser`, `UseCaptchaForgottenUserName`, `UseCaptchaForgottenPassword`, `ShowAcceptImageUse`, `ShowAcceptRegulation`, `ShowPhoneVerification`, `ShowPersonalNumberVerification`, `ForgotPassShowPersNumField`, `ForgotPassShowPhoneNum` og `ForgotUsernameShowPersNumField`. |
| `passwordValidation` | Overfør de lokale reglene med `name`, `regex`, `errorMessage` og `description`. Behold seksjonsdeklarasjonen fra den nye konfigurasjonen. Seksjonen må inneholde minst én gyldig regel. |
| `system.serviceModel` | Bruk den aktive installasjonens adresse, binding, sikkerhetsinnstillinger og eventuelle tjenesteidentitet for både `IDMServices.ActivationCodes.IActivationCodes` og `IDMServices.Profiles.IProfiles`. Bytt ut eksemplene for disse kontraktene i den medfølgende konfigurasjonen med ett klientendepunkt per kontrakt. |
| `system.web`, `runtime` og `system.codedom` | Behold de nye verdiene for 4.8.1, UTF-8, sikre cookies og assembly-bindinger. Overfør driftsinnstillinger installasjonen trenger, som en eksisterende `machineKey` der den brukes. Valider eventuelt tilpasset sesjonsoppsett i testmiljøet. |
| Logging | Overfør ønsket mappe, loggnivå og rotasjon til den medfølgende `NLog.config`. Utelat den gamle `log4net`-seksjonen og deklarasjonen i `configSections`. Gi app-poolens identitet tilgang til loggmappen og oppdater eventuelle logginnsamlere. |
| Egen CSS, egne PDF-er og IIS-regler | Flytt over lokale tilpasninger enkeltvis, og verifiser dem mot den nye versjonen. |

Miljøspesifikke byggeprosesser kan fortsatt bruke egne `Web.*.config`-transformasjoner. Oppdater transformasjonene mot den nye malen, og kontroller det ferdig transformerte resultatet før publisering.

#### Konfigurasjon
Portalen trenger et tilgjengelig endepunkt for både ActivationCodes og Profiles. Utdraget viser ActivationCodes-delen for en lokal tjeneste. Legg til tilsvarende binding og endepunkt for Profiles i de samme seksjonene.

```xml
<system.serviceModel>
    <bindings>
        <netTcpBinding>
        <binding name="NetTcpBinding_IActivationCodes" />
        </netTcpBinding>
    </bindings>
    <client>
        <endpoint address="net.tcp://localhost/Users/ActivationCodes.svc/soap" binding="netTcpBinding" bindingConfiguration="NetTcpBinding_IActivationCodes" contract="IDMServices.ActivationCodes.IActivationCodes" name="NetTcpBinding_IActivationCodes">
        </endpoint>
    </client>
</system.serviceModel>
```
##### Passordvalidering
I web.config ligger det en egen seksjon for konfigurering av passordvalideringsregler. Som standard følger det med 6 regler (et tall, en stor bokstav, en liten bokstav, et spesialtegn, 9 tegn, ikke æøå eller udefinerte tegn). Disse angis med en regex. 

```xml
<passwordValidation>
    <add name="HasNumbers" regex="[0-9]+" errorMessage="Passordet må inneholde et tall." description="Et tall" />
    <add name="HasUpperChar" regex="[A-Z]+" errorMessage="Passordet må ha minimum en stor bokstav." description="En stor bokstav" />
    <add name="HasLowerChar" regex="[a-z]+" errorMessage="Passordet må ha minimum en liten bokstav." description="En liten bokstav" />
    <add name="HasSpecialChar" regex="[!@#$%^*()_+=;:.?,-]+" errorMessage="Passordet må ha minimum et spesialtegn (!@#$%^*()_+=;:.?,-)." description="Et spesialtegn" />
    <add name="HasMinimumChars" regex=".{9,}" errorMessage="Passordet må bestå av minimum 9 tegn." description="9 tegn" />
    <add name="Whitelist" regex="^[a-zA-Z0-9!@#$%^*()_+=;:.?,-]*$" errorMessage="Passordet kan ikke ha æøå eller andre udefinerte tegn." description="Ikke æøå eller udefinerte tegn" />
  </passwordValidation>
```

Man kan legge til flere regler, eller fjerne (kommentere ut) eksisterende regler etter eget behov. Vær da oppmerksom på at både **name**, **regex**, **errorMessage** og **description** må være satt for at valideringen skal virke.

Ved endring av eksisterende regex, må man være oppmerksom på at visse spesialtegn må escapes i xml (".<>&). Ellers anbefales https://regex101.com/ for bygging og testing av regex.

#### Logging
Logging må konfigureres i egen fil, Nlog.config. Her angis blant annet mappen for hvor loggene lagres. Default er C:\TEMP\StartGlemt

***

#### Stiler

Alle endringer om farger og fonter kan gjøres via file style-settings.scss. Denne finnes i mappa Content>SCSS. Det er slik at man kan endre verdien på variablene for å tilpasse look-and-feel'en til en kommune sin grafisk profil.

```scss

// -------------------------------------------------- VARIABLES

// fonts

@import url('https://fonts.googleapis.com/css?family=Roboto:100,100i,300,300i,400,400i,500,500i,700,700i,900,900i');
@import url('https://fonts.googleapis.com/css?family=Roboto+Mono:100,300,400,500,700');

// font families

$font-default: 'Roboto', Arial, sans-serif;
$font-mono: 'Roboto Mono', Consolas, monospace;

// font sizes

$fs-default: 16px;
$fs-xxs: 11px;
$fs-xs: 13px;
$fs-sm: 14px;
$fs-md: 20px;
$fs-lg: 28px;
$fs-xl: 32px;

// font weights

$fw-thin: 100;
$fw-light: 300;
$fw-regular: 400;
$fw-medium: 500;
$fw-bold: 700;
$fw-black: 900;

// support colors

$white: #fff;
$black: #333;
$dark-grey: #666;
$medium-grey: #888;
$light-grey: #e5e5e5;
$light-grey: #d7d7d7;


// layout colors

$primary-color: #7a1668;
$secondary-color: #513f35;
$feature-color1: #0b8797;
$feature-color2: #d0eaed;

$danger-color: #ff0000;
$success-color: #008000;

$alert-success: #8bd495;
$alert-success-border-color: #00a651;
$alert-fail: #e71924;
$alert-fail-border-color: #ed1c24;

// text colors

$text-color: $secondary-color;
$placeholder-color: #837067;

// frontpage icons url

$iconuser : "../images/icon-user.png";
$iconkey : "../images/icon-key.png";
$iconinfo : "../images/icon-info.png";
$iconuserhover : "../images/icon-user2.png";
$iconkeyhover: "../images/icon-key2.png";
$iconinfohover : "../images/icon-info2.png";

// media queries breakpoints (follows bootstrap)

$breakpoint-xs: 480px;
$breakpoint-sm: 768px;
$breakpoint-md: "992px";
$breakpoint-lg: 1200px;

```

Etter å ha utført endringer må man kompilere scss-filene med feks web compiler dersom man ikke har en compiler installert fra før av. Feks kan man bruker https://marketplace.visualstudio.com/items?itemName=MadsKristensen.WebCompiler, men det finnes mange andre måter å gjøre det på, feks i kommandolinja.

#### Logo

For en installasjon med egen logo, legg PNG-filen i `Content/images/company-logo.png`. Portalen leser den fra installasjonsmappen. Den medfølgende `company-logo.svg` brukes når PNG-filen mangler.

