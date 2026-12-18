[CmdletBinding(DefaultParameterSetName = 'Demo')]
param(
    [Parameter(ParameterSetName = 'Demo')]
    [ValidateRange(1024, 65535)]
    [int]$Port = 64357,
    [string]$NuGetPath = 'nuget.exe',
    [Parameter(ParameterSetName = 'Demo')]
    [string]$IisExpressPath,
    [string]$DotNetPath,
    [Parameter(ParameterSetName = 'Demo')]
    [switch]$EnableCaptcha,
    [Parameter(ParameterSetName = 'Demo')]
    [switch]$Test,
    [Parameter(Mandatory, ParameterSetName = 'Publish')]
    [switch]$Publish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$projectDirectory = Join-Path $root 'UserITAccessPortal'
$projectPath = Join-Path $projectDirectory 'VigoBAS-Start.csproj'
$packages = Join-Path $root 'packages'
$localDirectory = Join-Path $root '.local'

if (!$Publish -and !$IisExpressPath) {
    $IisExpressPath = @(
        "$env:ProgramFiles\IIS Express\iisexpress.exe"
        "${env:ProgramFiles(x86)}\IIS Express\iisexpress.exe"
        (Join-Path $localDirectory 'tools\iis\IIS Express\iisexpress.exe')
    ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$Publish -and (!$IisExpressPath -or !(Test-Path -LiteralPath $IisExpressPath))) {
    throw 'Installer IIS 10 Express, eller oppgi banen med -IisExpressPath.'
}
if ($NuGetPath -eq 'nuget.exe' -and !(Get-Command $NuGetPath -ErrorAction SilentlyContinue)) {
    $NuGetPath = Join-Path $localDirectory 'tools\nuget.exe'
}
if (!(Get-Command $NuGetPath -ErrorAction SilentlyContinue)) {
    throw 'Legg en nyere nuget.exe på PATH, eller oppgi banen med -NuGetPath.'
}

& $NuGetPath restore (Join-Path $projectDirectory 'packages.config') -PackagesDirectory $packages -ConfigFile (Join-Path $root 'NuGet.Config') -NonInteractive
if ($LASTEXITCODE) { throw 'NuGet restore feilet.' }

$configuration = if ($Publish) { 'Release' } else { 'Debug' }
$stagePrefix = if ($Publish) { 'release-' } else { 'demo-' }
$stage = Join-Path $localDirectory ($stagePrefix + [Guid]::NewGuid().ToString('N'))
$bin = Join-Path $stage 'bin'
New-Item -ItemType Directory -Path $bin -Force | Out-Null

# The script copies web content below. Skip the MSBuild target that stages _PublishedWebsites in OutDir.
$buildArguments = @(
    $projectPath
    "/p:Configuration=$configuration"
    "/p:OutDir=$bin"
    '/p:SkipWebApplicationTargets=true'
    '/p:RoslynRegisterInConfig=false'
    '/p:RoslynCopyToOutDir=false'
    '/nologo'
    '/verbosity:minimal'
)
$msbuild = Get-Command msbuild.exe -ErrorAction SilentlyContinue
if ($msbuild -and !$DotNetPath) {
    & $msbuild.Source @buildArguments
    if ($LASTEXITCODE) { throw 'MSBuild feilet.' }
} else {
    if (!$DotNetPath) {
        $DotNetPath = 'dotnet.exe'
        if (!(Get-Command dotnet.exe -ErrorAction SilentlyContinue) -or !(& dotnet.exe --list-sdks)) {
            $rider = Join-Path $env:ProgramFiles 'JetBrains\Rider'
            if (Test-Path -LiteralPath $rider) {
                $sdk = Get-ChildItem -LiteralPath $rider -Filter MSBuild.dll -Recurse |
                    Where-Object { $_.Directory.Parent.Name -eq 'sdk' } |
                    Select-Object -First 1
                if ($sdk) {
                    $DotNetPath = Join-Path $sdk.Directory.Parent.Parent.FullName 'dotnet.exe'
                }
            }
        }
    }
    & $NuGetPath install Microsoft.NETFramework.ReferenceAssemblies.net481 -Version 1.0.3 -OutputDirectory $localDirectory -NonInteractive -Source https://api.nuget.org/v3/index.json
    if ($LASTEXITCODE) { throw 'Kunne ikke hente .NET Framework 4.8.1-referansene.' }
    $framework = Join-Path $localDirectory 'Microsoft.NETFramework.ReferenceAssemblies.net481.1.0.3\build'
    & $DotNetPath msbuild @buildArguments "/p:TargetFrameworkRootPath=$framework"
    if ($LASTEXITCODE) { throw 'MSBuild feilet. Bruk en .NET SDK eller oppgi banen til Riders dotnet.exe med -DotNetPath.' }
}

[xml]$project = Get-Content -Raw -LiteralPath $projectPath
foreach ($item in $project.Project.ItemGroup.Content) {
    if (!$item.Include) { continue }
    $destination = Join-Path $stage $item.Include
    New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectDirectory $item.Include) -Destination $destination
}
$roslyn = Join-Path $packages 'Microsoft.CodeDom.Providers.DotNetCompilerPlatform.4.1.0\tools\roslyn-4.1.0'
Copy-Item -LiteralPath $roslyn -Destination (Join-Path $bin 'roslyn') -Recurse

if ($Publish) {
    $archive = "$stage.zip"
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $archive
    Write-Host "Release-mappe for IIS: $stage"
    Write-Host "ZIP-pakke: $archive"
    return
}

$webConfig = Join-Path $stage 'Web.config'
$config = [System.Xml.XmlDocument]::new()
$config.PreserveWhitespace = $true
$config.Load($webConfig)
$demo = $config.CreateElement('add')
$demo.SetAttribute('key', 'UseLocalDemo')
$demo.SetAttribute('value', 'true')
$config.configuration.appSettings.AppendChild($demo) | Out-Null
foreach ($setting in $config.configuration.appSettings.add) {
    if ($setting.key.StartsWith('UseCaptcha')) { $setting.value = $EnableCaptcha.IsPresent.ToString().ToLowerInvariant() }
}
$config.configuration.'system.web'.httpCookies.requireSSL = 'false'
$config.configuration.'system.web'.customErrors.mode = 'Off'
$config.configuration.'system.serviceModel'.client.RemoveAll()
$config.Save($webConfig)

$url = "http://localhost:$Port"
$serverArguments = @("/path:`"$stage`"", "/port:$Port", '/clr:v4.0', '/systray:false')
if (!$Test) {
    $server = Start-Process -FilePath $IisExpressPath -ArgumentList $serverArguments -PassThru -WindowStyle Hidden
    Write-Host "Demoportalen er tilgjengelig på $url. Avslutt med Ctrl+C."
    try {
        Wait-Process -Id $server.Id
        if ($server.ExitCode) { throw "IIS Express feilet med kode $($server.ExitCode)." }
    } finally {
        if (!$server.HasExited) { Stop-Process -Id $server.Id }
    }
    return
}

$testAssembly = Join-Path $localDirectory ('AccountPolicyTests-' + [Guid]::NewGuid().ToString('N') + '.dll')
try {
    & (Join-Path $roslyn 'csc.exe') /nologo /target:library "/out:$testAssembly" (Join-Path $root 'tests\AccountPolicyTests.cs') (Join-Path $projectDirectory 'Models\AccountFlow.cs') (Join-Path $projectDirectory 'DataAccess\AccountAttemptLimit.cs') (Join-Path $projectDirectory 'PhoneNumber.cs')
    if ($LASTEXITCODE) { throw 'Kompilering av policytestene feilet.' }
    $suite = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($testAssembly))
    $suite.GetType('AccountPolicyTests').GetMethod('Run').Invoke($null, $null)
} finally {
    if (Test-Path -LiteralPath $testAssembly) { Remove-Item -LiteralPath $testAssembly }
}

$server = Start-Process -FilePath $IisExpressPath -ArgumentList $serverArguments -PassThru -WindowStyle Hidden
try {
    & (Join-Path $root 'tests\Portal.Smoke.ps1') -BaseUrl $url -SitePath $stage -ExpectCaptcha:$EnableCaptcha
} finally {
    if (!$server.HasExited) { Stop-Process -Id $server.Id }
}
