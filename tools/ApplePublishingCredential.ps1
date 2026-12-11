<#
.SYNOPSIS
Stores or retrieves the authorized Apple upload credential in Windows Credential Manager.
.DESCRIPTION
Get returns a PSCredential for in-process use only. Never print its password.
Save requires an existing PSCredential; this helper does not prompt or accept plaintext.
The credential persists for this Windows user on this computer, independently of chats.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Status','Save','Get')][string]$Mode,
    [Parameter(Mandatory)][string]$Account,
    [ValidatePattern('^OpenSleepMusic\.AppStoreConnect(?:\.[A-Za-z0-9._-]+)?$')]
    [string]$Target='OpenSleepMusic.AppStoreConnect',
    [pscredential]$Credential
)
$ErrorActionPreference='Stop'
if (-not [OperatingSystem]::IsWindows()) { throw 'Windows Credential Manager requires Windows.' }
if ([string]::IsNullOrWhiteSpace($Account)) { throw 'An exact Apple account is required.' }
if (-not ('OpenSleepMusicPublishing.NativeCredential' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace OpenSleepMusicPublishing {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    public struct Credential {
        public uint Flags, Type;
        public string TargetName, Comment;
        public long LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist, AttributeCount;
        public IntPtr Attributes;
        public string TargetAlias, UserName;
    }
    public static class NativeCredential {
        [DllImport("advapi32.dll", EntryPoint="CredReadW", CharSet=CharSet.Unicode, SetLastError=true)]
        public static extern bool Read(string target, uint type, uint flags, out IntPtr value);
        [DllImport("advapi32.dll", EntryPoint="CredWriteW", CharSet=CharSet.Unicode, SetLastError=true)]
        public static extern bool Write(ref Credential value, uint flags);
        [DllImport("advapi32.dll", EntryPoint="CredFree")]
        public static extern void Free(IntPtr value);
    }
}
'@
}
$taskPointer=[IntPtr]::Zero
$taskFound=[OpenSleepMusicPublishing.NativeCredential]::Read($Target,1,0,[ref]$taskPointer)
if (-not $taskFound -and [Runtime.InteropServices.Marshal]::GetLastWin32Error() -ne 1168) {
    throw 'Windows Credential Manager could not be read.'
}
try {
    if ($taskFound) {
        $taskRecord=[Runtime.InteropServices.Marshal]::PtrToStructure($taskPointer,[type][OpenSleepMusicPublishing.Credential])
        if ($taskRecord.UserName -ine $Account -or $taskRecord.Type -ne 1 -or $taskRecord.Persist -ne 2) {
            throw 'The existing publishing credential has a different account or scope.'
        }
    }
    if ($Mode -eq 'Status') {
        [pscustomobject]@{Target=$Target;Account=$Account;Exists=$taskFound;Storage='Windows Credential Manager';Persistence='Current user, local computer'}
        return
    }
    if ($Mode -eq 'Get') {
        if (-not $taskFound) { throw 'No persistent Apple upload credential is configured.' }
        if ($taskRecord.CredentialBlobSize -eq 0 -or $taskRecord.CredentialBlobSize -gt 2048 -or ($taskRecord.CredentialBlobSize % 2)) { throw 'Invalid publishing credential encoding.' }
        $taskPassword=[Security.SecureString]::new()
        for ($taskOffset=0;$taskOffset -lt $taskRecord.CredentialBlobSize;$taskOffset+=2) {
            $taskPassword.AppendChar([char][uint16][Runtime.InteropServices.Marshal]::ReadInt16($taskRecord.CredentialBlob,$taskOffset))
        }
        $taskPassword.MakeReadOnly()
        [pscredential]::new($taskRecord.UserName,$taskPassword)
        return
    }
    if ($taskFound) { throw 'Preserve the existing publishing credential; inspect it before replacing it.' }
    if (-not $Credential -or $Credential.UserName -ine $Account -or $Credential.Password.Length -eq 0 -or $Credential.Password.Length -gt 512) { throw 'A matching nonempty PSCredential is required.' }
    $taskBlob=[Runtime.InteropServices.Marshal]::SecureStringToCoTaskMemUnicode($Credential.Password)
    try {
        $taskNew=[OpenSleepMusicPublishing.Credential]::new()
        $taskNew.Type=1
        $taskNew.TargetName=$Target
        $taskNew.Comment='Open Sleep Music App Store Connect package upload; persistent maintainer-authorized credential'
        $taskNew.UserName=$Account
        $taskNew.Persist=2
        $taskNew.CredentialBlobSize=$Credential.Password.Length*2
        $taskNew.CredentialBlob=$taskBlob
        if (-not [OpenSleepMusicPublishing.NativeCredential]::Write([ref]$taskNew,0)) { throw 'Could not save the publishing credential.' }
    } finally { [Runtime.InteropServices.Marshal]::ZeroFreeCoTaskMemUnicode($taskBlob) }
    [pscustomobject]@{Target=$Target;Account=$Account;Saved=$true;Storage='Windows Credential Manager'}
} finally {
    if ($taskPointer -ne [IntPtr]::Zero) { [OpenSleepMusicPublishing.NativeCredential]::Free($taskPointer) }
}
