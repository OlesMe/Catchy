param(
	[switch]$SkipBuild,
	[switch]$SkipTests,
	[switch]$SkipMarkdown
)

$ErrorActionPreference = "Stop"

# A native command's failure does not stop the script by itself: every step checks its exit code.
function Invoke-Gate([string]$Name, [scriptblock]$Command) {
	Write-Host "[quality-local] $Name"
	& $Command
	if ($LASTEXITCODE -ne 0) {
		Write-Host "[quality-local] FAILED: $Name (exit code $LASTEXITCODE)"
		exit $LASTEXITCODE
	}
}

Write-Host "[quality-local] Starting local quality gates..."

if (-not $SkipMarkdown) {
	Invoke-Gate "Markdown lint" { npx --yes markdownlint-cli2@0.14.0 "README.md" "CONTRIBUTING.md" "docs/**/*.md" }
}

if (-not $SkipBuild) {
	Invoke-Gate "Build solution (Release)" { dotnet build CatchyAssertions.slnx -c Release -m:1 }
}

if (-not $SkipTests) {
	# The suites run the Release build above (-SkipBuild: the existing one). MSBuild switches such as -m:1 must not reach
	# dotnet test: under Microsoft.Testing.Platform it passes them to the test application, which rejects them.
	Invoke-Gate "Core tests" { dotnet test tests/CatchyCoreTests/CatchyCoreTests.csproj -c Release --no-build }
	Invoke-Gate "Source generator tests" { dotnet test tests/CatchySourceGenTests/CatchySourceGenTests.csproj -c Release --no-build }
}

Write-Host "[quality-local] All selected gates passed."
