param(
    [string]$RepositoryRoot = (Join-Path $PSScriptRoot '..')
)
$ErrorActionPreference = 'Stop'

function Read-Plist([string]$RelativePath) {
    $document = [System.Xml.XmlDocument]::new()
    # Never retrieve the external Apple DTD during this offline configuration check.
    $document.XmlResolver = $null
    $document.Load((Join-Path $RepositoryRoot $RelativePath))
    return $document
}

$ios = Read-Plist 'src/OpenSleepMusic.App/Platforms/iOS/Info.plist'
$modes = @($ios.SelectNodes('/plist/dict/key[text()="UIBackgroundModes"]/following-sibling::*[1]/string') | ForEach-Object { $_.InnerText })
if ($modes.Count -ne 1 -or $modes[0] -ne 'audio') {
    throw 'iOS must declare the audio background mode without unrelated background capabilities.'
}
$families = @($ios.SelectNodes('/plist/dict/key[text()="UIDeviceFamily"]/following-sibling::*[1]/integer') | ForEach-Object { $_.InnerText })
if ($families.Count -ne 2 -or '1' -notin $families -or '2' -notin $families) {
    throw 'The iOS app must retain both iPhone and iPad support.'
}
if ($ios.SelectSingleNode('/plist/dict/key[text()="NSAppTransportSecurity"]')) {
    throw 'Review any new App Transport Security configuration before changing the Apple baseline.'
}

# Xcode 27 builds can compile yet fail at launch if scene startup is absent.
foreach ($platform in @('iOS', 'MacCatalyst')) {
    $plist = Read-Plist "src/OpenSleepMusic.App/Platforms/$platform/Info.plist"
    $scene = $plist.SelectSingleNode('/plist/dict/key[text()="UIApplicationSceneManifest"]/following-sibling::*[1][self::dict]')
    if ($null -eq $scene) { throw "$platform must adopt the UIKit scene lifecycle." }
    if ($null -eq $scene.SelectSingleNode('key[text()="UIApplicationSupportsMultipleScenes"]/following-sibling::*[1][self::false]')) {
        throw "$platform must explicitly retain a single scene."
    }
    $configurations = @($scene.SelectNodes('key[text()="UISceneConfigurations"]/following-sibling::*[1]/key[text()="UIWindowSceneSessionRoleApplication"]/following-sibling::*[1]/dict'))
    if ($configurations.Count -ne 1) { throw "$platform must have exactly one application scene configuration." }
    $configuration = $configurations[0]
    $name = $configuration.SelectSingleNode('key[text()="UISceneConfigurationName"]/following-sibling::*[1]').InnerText
    $delegateName = $configuration.SelectSingleNode('key[text()="UISceneDelegateClassName"]/following-sibling::*[1]').InnerText
    if ($name -ne '__MAUI_DEFAULT_SCENE_CONFIGURATION__' -or $delegateName -ne 'SceneDelegate') {
        throw "$platform scene startup must use the registered MAUI scene delegate and default configuration."
    }
    $delegateSource = Get-Content -LiteralPath (Join-Path $RepositoryRoot "src/OpenSleepMusic.App/Platforms/$platform/SceneDelegate.cs") -Raw
    if ($delegateSource -notmatch '\[Register\("SceneDelegate"\)\]' -or $delegateSource -notmatch 'public class SceneDelegate\s*:\s*MauiUISceneDelegate') {
        throw "$platform is missing its registered MAUI scene delegate."
    }
}

# Evaluate actual SDK items, including conditional asset routing and duplicates.
$project = Join-Path $RepositoryRoot 'src/OpenSleepMusic.App/OpenSleepMusic.App.csproj'
foreach ($platform in @('ios', 'maccatalyst', 'android', 'windows10.0.19041.0')) {
    $evaluated = & dotnet msbuild $project -nologo "-p:TargetFramework=net10.0-$platform" -getItem:MauiAsset,BundleResource -getProperty:SupportedOSPlatformVersion
    if ($LASTEXITCODE -ne 0) { throw "Cannot evaluate the $platform asset configuration." }
    $configuration = ($evaluated -join "`n") | ConvertFrom-Json
    if ($platform -eq 'maccatalyst' -and [version]$configuration.Properties.SupportedOSPlatformVersion -lt [version]'17.0') {
        throw 'The .NET Mac Catalyst 27 SDK requires a deployment target of at least 17.0.'
    }
    foreach ($language in @('de', 'en')) {
        $assets = @($configuration.Items.MauiAsset | Where-Object { $_.LogicalName -eq "privacy-notice.$language.md" })
        if ($assets.Count -ne 1) { throw "$platform must package exactly one $language privacy notice." }
        $relative = switch ($platform) {
            'ios' { "docs/apple/app-store-privacy-notice.$language.md" }
            'maccatalyst' { "docs/apple/mac-app-store-privacy-notice.$language.md" }
            default { "docs/google-play/privacy-notice.$language.md" }
        }
        $expected = [IO.Path]::GetFullPath((Join-Path $RepositoryRoot $relative))
        if ($assets[0].FullPath -ne $expected -or -not (Test-Path -LiteralPath $expected)) {
            throw "Unexpected $language privacy notice for $platform."
        }
    }
    if ($platform -in @('ios', 'maccatalyst')) {
        $manifests = @($configuration.Items.BundleResource | Where-Object { [IO.Path]::GetFileName($_.FullPath) -eq 'PrivacyInfo.xcprivacy' })
        if ($manifests.Count -ne 1) { throw "$platform must include exactly one app privacy manifest." }
    }
}
$requiredReasons = @{
    NSPrivacyAccessedAPICategoryFileTimestamp = 'C617.1'
    NSPrivacyAccessedAPICategorySystemBootTime = '35F9.1'
    NSPrivacyAccessedAPICategoryDiskSpace = 'E174.1'
    NSPrivacyAccessedAPICategoryUserDefaults = 'CA92.1'
}
foreach ($applePlatform in @('iOS', 'MacCatalyst')) {
    $privacy = Read-Plist "src/OpenSleepMusic.App/Platforms/$applePlatform/Resources/PrivacyInfo.xcprivacy"
    foreach ($category in $requiredReasons.Keys) {
        $entry = $privacy.SelectSingleNode("/plist/dict/key[text()='NSPrivacyAccessedAPITypes']/following-sibling::*[1]/dict[key[text()='NSPrivacyAccessedAPIType']/following-sibling::*[1][text()='$category']]")
        if ($null -eq $entry) { throw "Missing required-reason API category: $category" }
        $reasons = @($entry.SelectNodes('key[text()="NSPrivacyAccessedAPITypeReasons"]/following-sibling::*[1]/string') | ForEach-Object { $_.InnerText })
        if ($requiredReasons[$category] -notin $reasons) { throw "Missing required reason for $category" }
    }
}
Write-Host 'Apple source configuration verified: single-scene startup, deployment targets, bilingual notice assets, iPhone/iPad, background audio, required-reason APIs and no ATS exceptions.'
Write-Host 'This does not verify compilation, the final bundle, signing, playback or device privacy behavior.'
