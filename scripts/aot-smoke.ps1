# Publishes tests/AotSmoke with NativeAOT, fails on any trimming or AOT warning, and runs the native test binary.
# Needs the C++ build tools of Visual Studio (NativeAOT links with link.exe, found through vswhere).
param([string]$Runtime = "win-x64")

$ErrorActionPreference = "Stop"

$vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer"
if ((Test-Path (Join-Path $vswhere "vswhere.exe")) -and -not ($env:PATH -split ";" -contains $vswhere)) {
	$env:PATH = "$env:PATH;$vswhere"
}

$out = Join-Path ([IO.Path]::GetTempPath()) "catchy-aot-smoke"
$log = Join-Path $out "publish.log"
New-Item -ItemType Directory -Force $out | Out-Null

Write-Host "[aot-smoke] Publishing with NativeAOT ($Runtime)..."
dotnet publish tests/AotSmoke/AotSmoke.csproj -c Release -r $Runtime -o $out -m:1 *> $log
if ($LASTEXITCODE -ne 0) {
	Get-Content $log | Select-String "error" | Select-Object -First 20
	Write-Host "[aot-smoke] FAILED: publish (exit code $LASTEXITCODE), log: $log"
	exit $LASTEXITCODE
}

$warnings = Get-Content $log | Select-String "warning (IL\d+|AOT)"
if ($warnings) {
	$warnings | Select-Object -Unique | ForEach-Object { Write-Host $_ }
	Write-Host "[aot-smoke] FAILED: $($warnings.Count) trimming/AOT warning(s), log: $log"
	exit 1
}

Write-Host "[aot-smoke] Running the native tests..."
& (Join-Path $out "AotSmoke.exe")
if ($LASTEXITCODE -ne 0) {
	Write-Host "[aot-smoke] FAILED: tests (exit code $LASTEXITCODE)"
	exit $LASTEXITCODE
}
Write-Host "[aot-smoke] Passed."
