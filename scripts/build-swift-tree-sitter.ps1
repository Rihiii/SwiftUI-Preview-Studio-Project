$ErrorActionPreference = "Stop"

# Build the Swift grammar against Tree-sitter ABI 14, which is supported by
# the TreeSitter.DotNet runtime included by this application.
$grammarCommit = "02f875aef2320dfcf73011a8889f4d5fb70e1445"
$grammarPath = Join-Path $env:RUNNER_TEMP "tree-sitter-swift"
$projectRoot = Split-Path -Parent $PSScriptRoot
$outputDirectory = Join-Path $projectRoot "src/SwiftUIPreviewStudio/native/win-x64"
$outputDll = Join-Path $outputDirectory "swift-tree-sitter-preview.dll"

if (Test-Path $grammarPath) {
    Remove-Item -LiteralPath $grammarPath -Recurse -Force
}

git clone --quiet https://github.com/alex-pinkus/tree-sitter-swift.git $grammarPath
if ($LASTEXITCODE -ne 0) { throw "Could not clone the pinned tree-sitter-swift grammar." }

Push-Location $grammarPath
try {
    git checkout --quiet --detach $grammarCommit
    if ($LASTEXITCODE -ne 0) { throw "Could not checkout pinned Swift grammar commit $grammarCommit." }

    npx --yes --package=tree-sitter-cli@0.25.10 tree-sitter generate --abi 14
    if ($LASTEXITCODE -ne 0) { throw "tree-sitter generate failed." }

    $parserSource = Join-Path $grammarPath "src/parser.c"
    $scannerSource = Join-Path $grammarPath "src/scanner.c"
    $includeDirectory = Join-Path $grammarPath "src"

    if (!(Test-Path $parserSource) -or !(Test-Path $scannerSource)) {
        throw "The generated Swift parser or external scanner source is missing."
    }

    New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

    & cl.exe /nologo /LD /O2 /MT /std:c11 /D_CRT_SECURE_NO_WARNINGS "/I$includeDirectory" $parserSource $scannerSource "/link" "/OUT:$outputDll"
    if ($LASTEXITCODE -ne 0) { throw "MSVC failed to compile the Swift grammar DLL." }

    if (!(Test-Path $outputDll)) { throw "Swift grammar DLL was not created: $outputDll" }
    Write-Host "Built ABI 14 Swift grammar: $outputDll"
    Get-Item $outputDll | Select-Object FullName, Length
}
finally {
    Pop-Location
}
