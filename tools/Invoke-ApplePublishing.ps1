<#
.SYNOPSIS
Uses a private workstation configuration for the noninteractive Apple package publisher.
#>
[CmdletBinding()]
param(
    [ValidateSet('Probe','Validate','Upload')][string]$Action='Validate',
    [string]$PackageManifest,
    [string]$ReportPath,
    [string]$ConfigPath=(Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'OpenSleepMusic/Publishing/apple-upload.json')
)
$ErrorActionPreference='Stop'
if (-not (Test-Path -LiteralPath $ConfigPath)) { throw 'Private Apple publishing configuration is missing; see docs/apple/publishing.md.' }
$taskConfig=Get-Content -LiteralPath $ConfigPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($taskConfig.version -ne 1) { throw 'Unsupported publishing configuration.' }
$taskArguments=@{Action=$Action;AppleAccount=$taskConfig.appleAccount;MacHost=$taskConfig.macHost;MacUser=$taskConfig.macUser;SshKeyPath=$taskConfig.sshKeyPath;KnownHostsPath=$taskConfig.knownHostsPath;RemoteHelperPath=$taskConfig.remoteHelperPath;DeveloperDirectory=$taskConfig.developerDirectory;CredentialTarget=$taskConfig.credentialTarget}
if ($PackageManifest) { $taskArguments.PackageManifest=$PackageManifest }
if ($ReportPath) { $taskArguments.ReportPath=$ReportPath }
if ($taskConfig.providerPublicId) { $taskArguments.ProviderPublicId=$taskConfig.providerPublicId }
& (Join-Path $PSScriptRoot 'Publish-ApplePackages.ps1') @taskArguments
