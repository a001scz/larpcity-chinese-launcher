$ErrorActionPreference = 'Stop'
$base = Split-Path -Parent $MyInvocation.MyCommand.Path
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (!(Test-Path -LiteralPath $compiler)) {
    throw '.NET Framework 4.x C# compiler was not found. Install a Windows .NET Framework developer pack.'
}
$outputDirectory = Join-Path $base 'artifacts'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$output = Join-Path $outputDirectory 'LarpCity-Chinese-Launcher.exe'
$sources = @(
    'ChineseLauncher.cs',
    'LauncherUpdates.cs',
    'LauncherUpdateInstaller.cs',
    'LauncherNotesFormatting.cs'
) | ForEach-Object { Join-Path $base ('src\' + $_) }
$arguments = @(
    '/nologo', '/utf8output', '/target:winexe', '/platform:anycpu', '/optimize+',
    ('/out:' + $output),
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll',
    '/reference:System.Web.Extensions.dll'
) + $sources
& $compiler $arguments
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath ($output + '.sha256.txt') -Value ($hash + '  ' + [IO.Path]::GetFileName($output)) -Encoding ASCII
Write-Host ('Built: ' + $output)
Write-Host ('SHA-256: ' + $hash)
