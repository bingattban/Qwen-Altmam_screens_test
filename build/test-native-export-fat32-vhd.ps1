param([Parameter(Mandatory=$true)][string]$ProbeExe)
$ErrorActionPreference = 'Stop'
# Only a newly allocated disposable GitHub-hosted runner image may be formatted.
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $env:RUNNER_TEMP) {
    throw 'FAT32 fixture requires a disposable GitHub-hosted runner'
}
$root = Join-Path $env:RUNNER_TEMP ("altamam-fat32-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $root -ErrorAction Stop | Out-Null
$imagePath = Join-Path $root 'fixture.vhd'
$process = $null
$priorNumbers = @(Get-Disk | ForEach-Object { $_.Number })
try {
    $commands = Join-Path $root 'create.txt'
    # DiskPart only creates the new file. It never selects or formats a disk.
    Set-Content -LiteralPath $commands -Value ('create vdisk file="' + $imagePath + '" maximum=128 type=expandable') -Encoding ascii
    & diskpart.exe /s $commands
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $imagePath -PathType Leaf)) { throw 'VHD creation failed' }
    Mount-DiskImage -ImagePath $imagePath -StorageType VHD -NoDriveLetter -ErrorAction Stop | Out-Null
    $image = Get-DiskImage -ImagePath $imagePath -ErrorAction Stop
    $disks = @($image | Get-Disk -ErrorAction Stop)
    if (-not $image.Attached -or $disks.Count -ne 1) { throw 'Unambiguous image-to-disk mapping required' }
    $disk = $disks[0]
    if ($priorNumbers -contains $disk.Number -or $disk.IsBoot -or $disk.IsSystem -or
        $disk.PartitionStyle -ne 'RAW' -or $disk.BusType -ne 'File Backed Virtual' -or $disk.Size -ne 128MB) {
        throw 'Refusing to modify a disk outside the fresh VHD fixture'
    }
    $partition = $disk | Initialize-Disk -PartitionStyle MBR -PassThru -ErrorAction Stop |
        New-Partition -AssignDriveLetter -UseMaximumSize -ErrorAction Stop
    if ($partition.DiskNumber -ne $disk.Number -or -not $partition.DriveLetter) { throw 'Unexpected fixture partition' }
    $volume = $partition | Format-Volume -FileSystem FAT32 -NewFileSystemLabel ALTAMAMTEST -Confirm:$false -Force -ErrorAction Stop
    if ($volume.FileSystem -ne 'FAT32' -or $volume.DriveLetter -ne $partition.DriveLetter) { throw 'FAT32 fixture verification failed' }
    $fixtureRoot = "$($partition.DriveLetter):\"
    $fixturePath = Join-Path $fixtureRoot 'altamam-fat32-fixture.db'
    if (Test-Path -LiteralPath $fixturePath) { throw 'Unexpected preexisting fixture' }
    [IO.File]::WriteAllBytes($fixturePath,[byte[]](1,2,3,4,5,6,7,8))
    $env:ALTAMAM_TEST_FAT32_PATH = $fixturePath
    $stdout = Join-Path $root 'probe.stdout.txt'
    $stderr = Join-Path $root 'probe.stderr.txt'
    $process = Start-Process -FilePath $ProbeExe -ArgumentList '--export-fat32-storage' -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    if (-not $process.WaitForExit(60000)) { throw 'FAT32 probe timed out after 60 seconds' }
    $output = Get-Content -LiteralPath $stdout -Raw
    Write-Host $output
    if ($process.ExitCode -ne 0 -or -not $output -or -not $output.Contains('NATIVE FAT32 STORAGE PASS')) {
        throw "FAT32 probe failed: $(Get-Content -LiteralPath $stderr -Raw)"
    }
}
finally {
    if ($null -ne $process -and -not $process.HasExited) {
        $process.Kill($true)
        if (-not $process.WaitForExit(10000)) { throw 'FAT32 child cleanup failed' }
    }
    Remove-Item Env:ALTAMAM_TEST_FAT32_PATH -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $imagePath) {
        $image = Get-DiskImage -ImagePath $imagePath -ErrorAction Stop
        if ($image.Attached) { Dismount-DiskImage -ImagePath $imagePath -ErrorAction Stop | Out-Null }
        if ((Get-DiskImage -ImagePath $imagePath -ErrorAction Stop).Attached) { throw 'VHD still attached' }
    }
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction Stop
}
Write-Host 'NATIVE FAT32 VHD CLEANUP PASS'
