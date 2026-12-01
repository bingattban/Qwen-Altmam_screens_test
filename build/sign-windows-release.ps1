# Authenticode: sign first-party executables, never third-party binaries.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('Application','Installer')][string]$Target)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($env:GITHUB_EVENT_NAME -eq 'pull_request' -or $env:BUILD_MODE -ne 'full' -or
    ($env:GITHUB_REF -ne 'refs/heads/main' -and $env:GITHUB_REF -notlike 'refs/tags/v*')) {
    Write-Host 'SIGNING SKIPPED: not a trusted full release.'
    return
}
if ([string]::IsNullOrWhiteSpace($env:WINDOWS_CERT_BASE64) -or
    [string]::IsNullOrEmpty($env:WINDOWS_CERT_PASSWORD) -or
    [string]::IsNullOrWhiteSpace($env:WINDOWS_CERT_ALIAS)) {
    Write-Host 'SIGNING SKIPPED: complete certificate secrets are unavailable; output is unsigned.'
    return
}
if ($env:RUNTIME -notin @('win-x86','win-x64')) { throw 'Unexpected Windows signing architecture.' }
$dir = Join-Path $env:RUNNER_TEMP "altamam-signing-$env:RUNTIME"
$pfx = Join-Path $dir 'bingattban.pfx'
$alias = $env:WINDOWS_CERT_ALIAS.Trim()
$stage = 'prepare temporary certificate'
$baseline = $null
$password = $null
try {
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    if (Test-Path -LiteralPath $pfx) { throw 'Unexpected existing certificate file.' }
    $bytes = [Convert]::FromBase64String($env:WINDOWS_CERT_BASE64)
    try { [IO.File]::WriteAllBytes($pfx, $bytes) }
    finally { [Array]::Clear($bytes, 0, $bytes.Length) }
    $password = ConvertTo-SecureString $env:WINDOWS_CERT_PASSWORD -AsPlainText -Force
    # No passwords on command line or in child-process environment.
    foreach ($key in @('WINDOWS_CERT_BASE64','WINDOWS_CERT_PASSWORD','WINDOWS_CERT_ALIAS')) {
        [Environment]::SetEnvironmentVariable($key, $null, 'Process')
    }
    $stage = 'locate Windows SDK SignTool'
    $sdk = Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Windows Kits\10\bin'
    $tool = Get-ChildItem -LiteralPath $sdk -Directory |
        Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
        Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Select-Object -First 1
    if (-not $tool) { throw 'Windows SDK SignTool is unavailable.' }

    $stage = 'inspect PFX and import non-exportable signing key'
    $baseline = @(Get-ChildItem Cert:\CurrentUser\My | ForEach-Object Thumbprint)
    $pfxData = Get-PfxData -FilePath $pfx -Password $password
    foreach ($candidate in @($pfxData.EndEntityCertificates) + @($pfxData.OtherCertificates)) {
        if ($null -ne $candidate -and $candidate.Thumbprint -in $baseline) {
            throw 'Refusing to overwrite existing runner certificate.'
        }
    }
    $imported = @(Import-PfxCertificate -FilePath $pfx -Password $password -CertStoreLocation Cert:\CurrentUser\My)
    $matches = @($imported | Where-Object {
        $_.HasPrivateKey -and
        ($_.FriendlyName -eq $alias -or
         $_.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false) -eq $alias -or
         $_.Thumbprint -eq $alias)
    })
    if ($matches.Count -ne 1) { throw 'Alias must uniquely match a private-key certificate.' }
    $certificate = $matches[0]
    $thumb = $certificate.Thumbprint
    if ($thumb -notmatch '^[0-9A-Fa-f]{40}$') { throw 'Unexpected certificate thumbprint.' }
    $now = Get-Date
    if ($certificate.NotBefore -gt $now -or $certificate.NotAfter -le $now) { throw 'Certificate is not currently valid.' }

    $stage = 'select first-party executable targets'
    if ($Target -eq 'Application') {
        $main = Join-Path $env:PUBLISH_DIR 'AlTamam.DesktopHost.exe'
        if (-not (Test-Path -LiteralPath $main -PathType Leaf)) { throw 'Published host not found.' }
        $files = @(Get-ChildItem -LiteralPath $env:PUBLISH_DIR -File -Filter 'AlTamam*.exe' | ForEach-Object FullName)
    } else {
        $setup = Join-Path 'artifacts' ('AlTamamDaily_{0}_Setup_{1}.exe' -f $env:RELEASE_VERSION,$env:RUNTIME)
        if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Compiled installer not found.' }
        $files = @((Resolve-Path -LiteralPath $setup).Path)
    }
    foreach ($file in $files) {
        $stage = 'sign ' + [IO.Path]::GetFileName($file)
        # /sha1 selects the certificate thumbprint, not the file digest.
        & $tool sign /s My /sha1 $thumb /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $file
        if ($LASTEXITCODE -ne 0) { throw 'SignTool signing failed.' }
        $stage = 'verify ' + [IO.Path]::GetFileName($file)
        & $tool verify /pa /all /tw $file
        if ($LASTEXITCODE -ne 0) { throw 'SignTool verification or timestamp check failed.' }
        $signature = Get-AuthenticodeSignature -LiteralPath $file
        if ($signature.Status -ne 'Valid' -or $null -eq $signature.SignerCertificate -or
            $signature.SignerCertificate.Thumbprint -ne $thumb -or $null -eq $signature.TimeStamperCertificate) {
            throw 'Authenticode signer, trust or timestamp verification failed.'
        }
    }
    Write-Host "AUTHENTICODE PASS: $Target ($env:RUNTIME); all first-party targets verified."
}
catch {
    throw "AUTHENTICODE FAILED at $stage. No signed artifact may be published."
}
finally {
    try {
        if ($null -ne $baseline) {
            foreach ($entry in @(Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Thumbprint -notin $baseline })) {
                $path = "Cert:\CurrentUser\My\$($entry.Thumbprint)"
                if ($entry.HasPrivateKey) { Remove-Item -Path $path -DeleteKey -Force }
                else { Remove-Item -Path $path -Force }
            }
        }
    }
    finally {
        if ($null -ne $password) { $password.Dispose() }
        foreach ($key in @('WINDOWS_CERT_BASE64','WINDOWS_CERT_PASSWORD','WINDOWS_CERT_ALIAS')) {
            [Environment]::SetEnvironmentVariable($key, $null, 'Process')
        }
        if (Test-Path -LiteralPath $pfx) { Remove-Item -LiteralPath $pfx -Force }
        if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Force }
    }
}
