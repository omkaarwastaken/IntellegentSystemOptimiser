# Makes the ZIP that people download: the app with .NET built in, and a short note. GitHub runs this for every release
# (see .github\workflows\release.yml). To make one yourself:
#
#   Packaging\New-Package.ps1 -Version 1.0.0 -Output UtilitySuite.zip
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Output
)

$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot '..\UtilitySuite\UtilitySuite.csproj'
$work = Join-Path ([IO.Path]::GetTempPath()) "UtilitySuite package $([Guid]::NewGuid().ToString('N'))"
$built = Join-Path $work 'built'
$package = Join-Path $work 'package'

try {
    # The component projects are programs too, and stay ordinary ones. Without the last setting .NET refuses to put
    # them inside a self-contained app.
    dotnet publish $project -c Release -r win-x64 --self-contained true -o $built `
        "-p:Version=$Version" `
        -p:PublishSingleFile=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none `
        -p:ValidateExecutableReferencesMatchSelfContained=false
    if ($LASTEXITCODE -ne 0) { throw "The build failed with code $LASTEXITCODE" }

    # The .dll files are Windows display parts. They could be packed inside the .exe, but .NET would then unpack them into
    # Temp, where any program could swap them before the app uses them as administrator.
    # The build also leaves settings for the separate command-line tools, which aren't needed.
    New-Item -ItemType Directory -Path $package | Out-Null
    Copy-Item -Path (Join-Path $built 'UtilitySuite.exe'), (Join-Path $built '*.dll') -Destination $package
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'READ ME FIRST.txt') -Destination $package

    Compress-Archive -Path (Join-Path $package '*') -DestinationPath $Output -Force
    Write-Host "Made $Output ($([Math]::Round((Get-Item -LiteralPath $Output).Length / 1MB)) MB)"
}
finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
