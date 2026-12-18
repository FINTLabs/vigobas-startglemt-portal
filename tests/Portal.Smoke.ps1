[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$BaseUrl,
    [string]$SitePath,
    [switch]$ExpectCaptcha
)

$ErrorActionPreference = 'Stop'
$uri = [uri]$BaseUrl
if (!$uri.IsLoopback) { throw 'Røyktesten krever en lokal demoportal.' }
Add-Type -AssemblyName System.Net.Http
$handler = New-Object System.Net.Http.HttpClientHandler
$handler.AllowAutoRedirect = $false
$handler.UseProxy = $false
$client = New-Object System.Net.Http.HttpClient($handler)
$client.BaseAddress = $uri

function Get-Page([string]$Path) {
    $client.GetAsync($Path).GetAwaiter().GetResult()
}

function Read-Page($Response) {
    if ([int]$Response.StatusCode -ne 200) {
        $body = $Response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $heading = [regex]::Match($body, '(?is)<title>(.*?)</title>').Groups[1].Value
        throw "Forventet HTTP 200 fra $($Response.RequestMessage.RequestUri), fikk $([int]$Response.StatusCode). $heading"
    }
    $Response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
}

function Post-Form([string]$Page, [string]$Action, [hashtable]$Fields) {
    $html = Read-Page (Get-Page $Page)
    if ($Action -eq '/') {
        $html = [regex]::Match($html, '(?s)<form\b[^>]*action="/"[^>]*>.*?</form>').Value
        if (!$html.Contains('Avbryt')) { throw "Fant ikke Avbryt-knappen på $Page." }
    }
    $token = [regex]::Match($html, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
    if (!$token) { throw "Fant ikke skjematoken på $Page." }
    $Fields['__RequestVerificationToken'] = [Net.WebUtility]::HtmlDecode($token)
    if ($Fields.ContainsKey('CaptchaInputText')) {
        $captchaToken = [regex]::Match($html, 'name="CaptchaDeText"[^>]*value="([^"]+)"').Groups[1].Value
        if (!$captchaToken) { throw "Fant ikke CAPTCHA-token på $Page." }
        $Fields['CaptchaDeText'] = [Net.WebUtility]::HtmlDecode($captchaToken)
    }
    $parameters = foreach ($entry in $Fields.GetEnumerator()) {
        [uri]::EscapeDataString($entry.Key) + '=' + [uri]::EscapeDataString([string]$entry.Value)
    }
    $content = New-Object System.Net.Http.StringContent(($parameters -join '&'), [Text.Encoding]::UTF8, 'application/x-www-form-urlencoded')
    $client.PostAsync($Action, $content).GetAwaiter().GetResult()
}

function Assert-Redirect($Response, [string]$Expected) {
    $location = [string]$Response.Headers.Location
    if ([int]$Response.StatusCode -ne 302 -or $location -ne $Expected) {
        throw "Forventet omdirigering til $Expected, fikk $([int]$Response.StatusCode) $location fra $($Response.RequestMessage.RequestUri)."
    }
}

function Assert-PasswordReveal([string]$Html) {
    foreach ($field in 'NewPassword', 'ConfirmPassword') {
        if ($Html -notmatch "<input\b(?=[^>]*id=`"$field`")(?=[^>]*type=`"password`")" -or
            $Html -notmatch "<button\b(?=[^>]*type=`"button`")(?=[^>]*aria-controls=`"$field`")") {
            throw "Fant ikke et skjult passordfelt med visningsknapp for $field."
        }
    }
}

try {
    $ready = $null
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        try { $ready = Get-Page '/'; break } catch { Start-Sleep -Milliseconds 500 }
    }
    if (!$ready) { throw "Ingen HTTP-respons fra $BaseUrl." }
    $homeHtml = Read-Page $ready
    if ($homeHtml.Contains('aria-current=')) {
        throw 'Ingen av brukerflytene skal være markert som aktiv på forsiden.'
    }
    if ($ready.Content.Headers.ContentType.CharSet -ne 'utf-8') {
        throw 'Portalen skal sende HTML som UTF-8.'
    }
    $stylesheetUrl = [regex]::Match($homeHtml, '<link[^>]+href="([^"]*/Content/SCSS/bundle[^"]*)"').Groups[1].Value
    if (!$stylesheetUrl) { throw 'Fant ikke CSS-bundlen på forsiden.' }
    $stylesheetUri = [uri]::new($ready.RequestMessage.RequestUri, [Net.WebUtility]::HtmlDecode($stylesheetUrl))
    $css = Read-Page (Get-Page $stylesheetUri)
    $cssAssets = @(
        [regex]::Matches($css, 'url\(\s*["'']?([^"''()]+\.(?:woff2?|png))["'']?\s*\)', 'IgnoreCase') |
            ForEach-Object { $_.Groups[1].Value } |
            Sort-Object -Unique
    )
    foreach ($extension in 'woff', 'woff2', 'png') {
        if (!($cssAssets -like "*.$extension")) { throw "Fant ingen .$extension-filer i CSS-bundlen." }
    }
    foreach ($asset in $cssAssets) {
        $assetUri = [uri]::new($stylesheetUri, $asset)
        $assetResponse = Get-Page $assetUri
        if ([int]$assetResponse.StatusCode -ne 200) {
            throw "CSS-ressursen $assetUri ga HTTP $([int]$assetResponse.StatusCode)."
        }
        $assetResponse.Dispose()
    }
    Write-Host "OK: $($cssAssets.Count) font- og bildefiler fra CSS-bundlen"

    $logoUrl = [regex]::Match($homeHtml, '<img class="logo__image" src="([^"]+)"').Groups[1].Value
    if (!$logoUrl) { throw 'Fant ikke logoen på forsiden.' }
    $logo = Get-Page $logoUrl
    $null = Read-Page $logo
    if ($logo.Content.Headers.ContentType.MediaType -ne 'image/svg+xml') {
        throw 'Logoen skal serveres som SVG.'
    }
    if ($SitePath) {
        $customLogo = Join-Path $SitePath 'Content\images\company-logo.png'
        if (Test-Path -LiteralPath $customLogo) { throw 'Demokopien inneholder allerede en lokal logo.' }
        Copy-Item -LiteralPath (Join-Path $SitePath 'Content\images\icon-info.png') -Destination $customLogo
        try {
            $homeHtml = Read-Page (Get-Page '/')
            $logoUrl = [regex]::Match($homeHtml, '<img class="logo__image" src="([^"]+)"').Groups[1].Value
            if ($logoUrl -notlike '*/company-logo.png') { throw 'Den lokale PNG-logoen skal ha forrang.' }
            $logo = Get-Page $logoUrl
            $null = Read-Page $logo
            if ($logo.Content.Headers.ContentType.MediaType -ne 'image/png') {
                throw 'Den lokale logoen skal serveres som PNG.'
            }
        } finally {
            Remove-Item -LiteralPath $customLogo
        }
        Write-Host 'OK: medfølgende SVG og lokal PNG-logo'
    }

    $firstActivationPage = Read-Page (Get-Page '/ActivateUser')
    $formTokens = @([regex]::Matches($firstActivationPage, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"') |
        ForEach-Object { $_.Groups[1].Value })
    if ($formTokens.Count -ne 2 -or $formTokens[0] -ne $formTokens[1]) {
        throw 'Hovedskjemaet og Avbryt skal bruke samme skjematoken på første besøk.'
    }

    if ($ExpectCaptcha) {
        Add-Type -AssemblyName System.Drawing
        $actions = @{
            ActivateUser = 'ValidateUserAndCode'
            ForgottenPassword = 'SendCode'
            ForgottenUsername = 'GetUsername'
        }
        foreach ($route in 'ActivateUser', 'ForgottenPassword', 'ForgottenUsername') {
            $form = Post-Form "/$route" "/$route/$($actions[$route])" @{
                Username = 'demo'
                Code = '123456'
                PhoneNumber = '99999999'
                PersonalNumber = '00000000000'
                CaptchaInputText = 'abcdef'
            }
            $page = Read-Page $form
            if (!$page.Contains('Feil Captchakode') -or
                $page -notmatch 'class="btn btn-secondary"') {
                throw "Skjemaet på /$route skal vise feilmeldingen og hovedknappen etter feil CAPTCHA."
            }
            if (!$form.Headers.Contains('Referrer-Policy') -or
                $form.Headers.GetValues('Referrer-Policy') -notcontains 'same-origin') {
                throw "Nettleseren må kunne sende en referanse på samme nettsted fra /$route."
            }
            if (!$page.Contains('Lag ny kode')) { throw "Fant ikke CAPTCHA på /$route." }
            $imageUrl = [regex]::Match($page, '<img[^>]+src="([^"]*Captcha[^"]+)"', 'IgnoreCase').Groups[1].Value
            if (!$imageUrl) { throw "Fant ikke CAPTCHA-bildet på /$route." }
            $imageUri = [uri]::new($client.BaseAddress, [Net.WebUtility]::HtmlDecode($imageUrl))
            $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Get, $imageUri)
            try {
                $request.Headers.Referrer = $form.RequestMessage.RequestUri
                $image = $client.SendAsync($request).GetAwaiter().GetResult()
                if ([int]$image.StatusCode -ne 200 -or $image.Content.Headers.ContentType.MediaType -notlike 'image/*') {
                    throw "CAPTCHA-bildet kunne ikke lastes på /$route."
                }
                $stream = $image.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
                $bitmap = [Drawing.Bitmap]::new($stream)
                try {
                    # CaptchaMvc's error bitmap has only a black background and red diagonals.
                    $background = $bitmap.GetPixel(0, [int]($bitmap.Height / 2))
                    if ($background.R -lt 200 -or $background.G -lt 200 -or $background.B -lt 200) {
                        throw "CAPTCHA returnerte feilbildet på /$route."
                    }
                } finally {
                    $bitmap.Dispose()
                }
            } finally {
                $request.Dispose()
            }
        }
        Write-Host 'OK: Feil CAPTCHA gir feilmelding, nytt bilde og hovedknapp i alle tre brukerflyter'
        return
    }

    Assert-Redirect (Post-Form '/ActivateUser' '/ActivateUser/ValidateUserAndCode' @{ Username='demo'; Code='123456' }) '/ActivateUser/VerifyPhoneNumber'
    $activationStep = Read-Page (Get-Page '/ActivateUser/VerifyPhoneNumber')
    $currentLinks = [regex]::Matches($activationStep, '<a[^>]*aria-current="location"[^>]*>')
    if ($currentLinks.Count -ne 2 -or ($currentLinks.Value -notmatch 'href="/ActivateUser"')) {
        throw 'Aktivering skal være markert som aktiv i både toppmenyen og mobilmenyen.'
    }
    Assert-Redirect (Post-Form '/ActivateUser/VerifyPhoneNumber' '/' @{}) '/'
    $cancelledStep = Get-Page '/ActivateUser/VerifyPhoneNumber'
    if ([int]$cancelledStep.StatusCode -ne 302 -or [uri]::new($uri, $cancelledStep.Headers.Location).AbsolutePath -ne '/') {
        throw 'Aktiveringssteget skal kreve ny godkjenning etter avbrudd.'
    }
    Assert-Redirect (Post-Form '/ActivateUser' '/ActivateUser/ValidateUserAndCode' @{ Username='demo'; Code='123456' }) '/ActivateUser/VerifyPhoneNumber'
    Assert-Redirect (Post-Form '/ActivateUser/VerifyPhoneNumber' '/ActivateUser/VerifyPhoneNumber' @{ PhoneNumber='99999999' }) '/ActivateUser/VerifyPersonalNumber'
    Assert-Redirect (Post-Form '/ActivateUser/VerifyPersonalNumber' '/ActivateUser/VerifyPersonalNumber' @{ PersonalNumber='00000000000' }) '/ActivateUser/AcceptRegulation'
    $null = Read-Page (Post-Form '/ActivateUser/AcceptRegulation' '/ActivateUser/AcceptRegulation' @{ AcceptedRegulation='false' })
    Assert-Redirect (Post-Form '/ActivateUser/AcceptRegulation' '/ActivateUser/AcceptRegulation' @{ AcceptedRegulation='true' }) '/ActivateUser/AcceptImageUse'
    Assert-Redirect (Post-Form '/ActivateUser/AcceptImageUse' '/ActivateUser/AcceptImageUse' @{ CanUseInternal='true'; CanUseExternal='false' }) '/ActivateUser/CreatePassword'
    $html = [Net.WebUtility]::HtmlDecode((Read-Page (Get-Page '/ActivateUser/CreatePassword')))
    Assert-PasswordReveal $html
    if (!$html.Contains('Ikke æøå eller udefinerte tegn')) {
        throw 'Passordreglene fra Web.config inneholder feil tegn.'
    }
    $requiredCharacters = 'Aa1-'
    $newPassword = [Guid]::NewGuid().ToString('N') + $requiredCharacters
    $mismatchedPassword = "${newPassword}x"
    $html = Read-Page (Post-Form '/ActivateUser/CreatePassword' '/ActivateUser/CreatePassword' @{ NewPassword=$newPassword; ConfirmPassword=$mismatchedPassword })
    if ($html.Contains($newPassword)) { throw 'Passord ble gjengitt i HTML.' }
    $password = @{ NewPassword=$newPassword; ConfirmPassword=$newPassword }
    Assert-Redirect (Post-Form '/ActivateUser/CreatePassword' '/ActivateUser/CreatePassword' $password.Clone()) '/ActivateUser/Finished'
    $finished = Read-Page (Get-Page '/ActivateUser/Finished')
    if ($finished -notmatch '<a[^>]*href="/"[^>]*>Avslutt</a>') {
        throw 'Fant ikke Avslutt-lenken til forsiden etter aktivering.'
    }
    Assert-Redirect (Get-Page '/ActivateUser/Finished') '/ActivateUser'
    Write-Host 'OK: kontoaktivering, reglement og passordvalidering'

    Assert-Redirect (Post-Form '/ForgottenPassword' '/ForgottenPassword/SendCode' @{ Username='demo'; PhoneNumber='99999999'; PersonalNumber='00000000000' }) '/ForgottenPassword/AddCode'
    Assert-Redirect (Post-Form '/ForgottenPassword/AddCode' '/' @{}) '/'
    Assert-Redirect (Get-Page '/ForgottenPassword/AddCode') '/ForgottenPassword'
    Assert-Redirect (Post-Form '/ForgottenPassword' '/ForgottenPassword/SendCode' @{ Username='demo'; PhoneNumber='99999999'; PersonalNumber='00000000000' }) '/ForgottenPassword/AddCode'
    $null = Read-Page (Post-Form '/ForgottenPassword/AddCode' '/ForgottenPassword/AddCode' @{ Code='000000' })
    Assert-Redirect (Post-Form '/ForgottenPassword/AddCode' '/ForgottenPassword/AddCode' @{ Code='654321' }) '/ForgottenPassword/CreatePassword'
    Assert-PasswordReveal (Read-Page (Get-Page '/ForgottenPassword/CreatePassword'))
    Assert-Redirect (Post-Form '/ForgottenPassword/CreatePassword' '/ForgottenPassword/CreatePassword' $password.Clone()) '/ForgottenPassword/Finished'
    $finished = [Net.WebUtility]::HtmlDecode((Read-Page (Get-Page '/ForgottenPassword/Finished')))
    if (!$finished.Contains('Passordet ditt er nå endret.') -or $finished -notmatch '<a[^>]*href="/"[^>]*>Avslutt</a>') {
        throw 'Bekreftelsessiden for passordbytte skal vise en bekreftelse og Avslutt-lenken.'
    }
    Assert-Redirect (Get-Page '/ForgottenPassword/Finished') '/ForgottenPassword'
    Write-Host 'OK: engangskode og passordgjenoppretting'

    Assert-Redirect (Post-Form '/ForgottenUsername' '/ForgottenUsername/GetUsername' @{ PhoneNumber='99999999'; PersonalNumber='00000000000' }) '/ForgottenUsername/Finished'
    $html = [Net.WebUtility]::HtmlDecode((Read-Page (Get-Page '/ForgottenUsername/Finished')))
    if (!$html.Contains('Forespørsel mottatt') -or !$html.Contains('Du får en SMS')) {
        throw 'Razor-visningen inneholder feil tegn.'
    }
    Write-Host 'OK: brukernavngjenoppretting'
} finally {
    $client.Dispose()
}
