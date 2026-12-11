<#
.SYNOPSIS
Validates or uploads verified Apple packages using a persistent local upload credential.
.DESCRIPTION
Requires an authorized release operation, an existing Mac/Xcode installation and
exact package hashes. Does not publish a Store version or accept agreements.
Credential Manager is read under the current Windows user. No password is passed
in SSH/altool arguments, written to disk, or requested interactively.
#>
[CmdletBinding()]
param(
    [ValidateSet('Probe','Validate','Upload')][string]$Action='Validate',
    [Parameter(Mandatory)][string]$AppleAccount,
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9.-]+$')][string]$MacHost,
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9._-]+$')][string]$MacUser,
    [Parameter(Mandatory)][string]$SshKeyPath,
    [Parameter(Mandatory)][string]$KnownHostsPath,
    [Parameter(Mandatory)][ValidatePattern('^/[A-Za-z0-9_./-]+$')][string]$RemoteHelperPath,
    [Parameter(Mandatory)][string]$DeveloperDirectory,
    [string]$PackageManifest,
    [string]$ReportPath,
    [string]$ProviderPublicId,
    [string]$CredentialTarget='OpenSleepMusic.AppStoreConnect'
)
$ErrorActionPreference='Stop'
if (-not [OperatingSystem]::IsWindows()) { throw 'This entry point uses Windows Credential Manager.' }
$taskCredential=$null
$taskProcess=[Diagnostics.Process]::new()
try {
    $taskCredential=& (Join-Path $PSScriptRoot 'ApplePublishingCredential.ps1') -Mode Get -Target $CredentialTarget -Account $AppleAccount
    $taskPackages=@()
    if ($Action -ne 'Probe') {
        if (-not $PackageManifest) { throw 'A manifest with exact Mac package paths and hashes is required.' }
        $taskPackages=@(Get-Content -LiteralPath $PackageManifest -Raw -Encoding UTF8 | ConvertFrom-Json)
        if (-not $taskPackages.Count) { throw 'The package manifest is empty.' }
        foreach ($taskPackage in $taskPackages) {
            if ($taskPackage.path -notmatch '^/.+\.(ipa|pkg)$' -or $taskPackage.sha256 -cnotmatch '^[a-f0-9]{64}$') { throw 'Invalid package path or hash.' }
        }
    }
    $taskProcess.StartInfo.FileName='ssh.exe'
    foreach ($taskArgument in @('-o','BatchMode=yes','-o','IdentitiesOnly=yes','-o','ConnectTimeout=30','-o','StrictHostKeyChecking=yes','-o',('UserKnownHostsFile='+[IO.Path]::GetFullPath($KnownHostsPath)),'-i',[IO.Path]::GetFullPath($SshKeyPath),($MacUser+'@'+$MacHost),('python3 '+$RemoteHelperPath))) {
        $taskProcess.StartInfo.ArgumentList.Add($taskArgument)
    }
    $taskProcess.StartInfo.UseShellExecute=$false
    $taskProcess.StartInfo.CreateNoWindow=$true
    $taskProcess.StartInfo.RedirectStandardInput=$true
    $taskProcess.StartInfo.RedirectStandardOutput=$true
    $taskProcess.StartInfo.RedirectStandardError=$true
    $taskProcess.StartInfo.StandardInputEncoding=[Text.UTF8Encoding]::new($false)
    $null=$taskProcess.Start()
    $taskErrors=$taskProcess.StandardError.ReadToEndAsync()
    $taskRequest=@{action=$Action;account=$AppleAccount;password=$taskCredential.GetNetworkCredential().Password;packages=$taskPackages;developerDirectory=$DeveloperDirectory;reportPath=$ReportPath;providerPublicId=$ProviderPublicId}
    $taskProcess.StandardInput.Write(($taskRequest | ConvertTo-Json -Compress -Depth 6))
    $taskProcess.StandardInput.Close()
    $taskRequest=$null
    while (($taskLine=$taskProcess.StandardOutput.ReadLine()) -ne $null) { Write-Output $taskLine }
    $taskProcess.WaitForExit()
    $taskErrorText=$taskErrors.GetAwaiter().GetResult()
    if ($taskErrorText) { Write-Output $taskErrorText }
    if ($taskProcess.ExitCode -ne 0) { throw 'Apple upload operation failed; inspect the scrubbed result above.' }
} finally {
    if ($taskCredential) { $taskCredential.Password.Dispose() }
    $taskCredential=$null
    $taskRequest=$null
    $taskProcess.Dispose()
}
