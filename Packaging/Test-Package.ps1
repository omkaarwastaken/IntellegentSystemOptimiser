# Proves that the download works on its own: it holds only what it should, and the app inside really opens without
# using a copy of .NET that happens to be installed.
#
#   Packaging\Test-Package.ps1 -Package UtilitySuite.zip
param(
    [Parameter(Mandatory)] [string] $Package,
    [string] $Version
)

$ErrorActionPreference = 'Stop'

# The space is deliberate: people unpack into folders like "New folder".
$folder = Join-Path ([IO.Path]::GetTempPath()) "Utility Suite test $([Guid]::NewGuid().ToString('N'))"
$app = $null

try {
    Expand-Archive -LiteralPath $Package -DestinationPath $folder

    # If .NET's display parts ever change, change DisplayParts in UtilitySuite\Remote\HelperSetup.cs too.
    $found = @(Get-ChildItem -LiteralPath $folder -Recurse -File | ForEach-Object { $_.FullName.Substring($folder.Length + 1) } | Sort-Object)
    $expected = @('D3DCompiler_47_cor3.dll', 'PenImc_cor3.dll', 'PresentationNative_cor3.dll', 'READ ME FIRST.txt',
        'UtilitySuite.exe', 'vcruntime140_cor3.dll', 'wpfgfx_cor3.dll') | Sort-Object
    if (($found -join '|') -ne ($expected -join '|')) { throw "The package should hold only $($expected -join ', '), but holds: $($found -join ', ')" }

    $exe = Join-Path $folder 'UtilitySuite.exe'
    if ($Version) {
        $actual = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion
        if ($actual -ne "$Version.0") { throw "Expected version $Version.0, but the app says $actual" }
    }

    $app = Start-Process -FilePath $exe -WorkingDirectory $folder -PassThru
    $deadline = (Get-Date).AddSeconds(60)
    do {
        Start-Sleep -Milliseconds 500
        $app.Refresh()
        if ($app.HasExited) { throw "The app closed by itself with code $($app.ExitCode)" }
    } until ($app.MainWindowTitle -eq 'Utility Suite' -or (Get-Date) -gt $deadline)
    if ($app.MainWindowTitle -ne 'Utility Suite') { throw "The app's window didn't open. Title: '$($app.MainWindowTitle)'" }

    $borrowed = @($app.Modules | Where-Object { $_.FileName -match '\\dotnet\\(shared|host)\\' })
    if ($borrowed) { throw "The app relies on an installed copy of .NET: $($borrowed[0].FileName)" }

    # .NET can unpack files into Temp\.net, where any program could swap them before the app uses them as administrator.
    $unpacked = @($app.Modules | Where-Object { $_.FileName -match '\\\.net\\' })
    if ($unpacked) { throw "The app loads files from a folder other programs can change: $($unpacked[0].FileName)" }

    Write-Host "Package is good: $($found -join ', '), and the app opens."
}
finally {
    if ($app -and -not $app.HasExited) {
        $app.Kill()
        $app.WaitForExit()
    }
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
