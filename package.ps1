$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $project = [xml](Get-Content ToneDock.csproj -Raw -Encoding UTF8)
    $version = $project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected X.Y.Z in ToneDock.csproj' }
    if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -cne "v$version") {
        throw "Expected tag v$version"
    }
    & .\build.bat standalone
    if ($LASTEXITCODE) { throw 'Publish failed' }
    $test = Start-Process -FilePath .\dist\ToneDock.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
    if ($test.ExitCode -ne 0) { throw 'Self-test failed' }
    dotnet build ToneDock.csproj -c Debug -p:ToneDockChecks=true -o bin/checks
    if ($LASTEXITCODE) { throw 'Checks build failed' }
    foreach ($flag in '--adaptive','--quick-test') {
        dotnet bin/checks/ToneDock.dll $flag
        if ($LASTEXITCODE) { throw "Failed: $flag" }
    }
    $name = "ToneDock-$version-win-x64.zip"
    $archive = Join-Path (New-Item -ItemType Directory -Force -Path artifacts).FullName $name
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $stream = [IO.File]::Create("$archive.tmp")
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in 'ToneDock.exe','LICENSE','licenses/Onest-OFL.txt','licenses/Unbounded-OFL.txt') {
                $path = (Resolve-Path -LiteralPath "dist/$file").Path
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$path,$file)
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    Move-Item -LiteralPath "$archive.tmp" -Destination $archive -Force
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name" | Set-Content -LiteralPath "$archive.sha256" -Encoding ASCII
    Write-Host "Ready: $archive"
} finally { Pop-Location }
