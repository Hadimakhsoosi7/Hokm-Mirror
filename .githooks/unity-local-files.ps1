# Run once per clone with Hide. Use Show before editing these assets or
# integrating upstream changes to them. Review git status before hiding again.
param(
    [Parameter(Mandatory)]
    [ValidateSet('Hide', 'Show', 'Status')]
    [string] $Action
)

$ErrorActionPreference = 'Stop'
$paths = @(
    'Assets/TetraSDK/GameServer/Resources/TetraOfflineData.bytes'
    'Assets/TextMesh Pro/Fonts/Vazir SDF.asset'
    'Assets/_Assets/Fonts/Lalezar-Fixed SDF.asset'
    'Assets/_Assets/Fonts/Lalezar-Gold.asset'
    'Assets/_Assets/Fonts/Lalezar-Underlay SDF.asset'
    'Assets/_Assets/Fonts/Numbers/FarsiNumbersLalezar SDF.asset'
)

Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    if ($Action -ne 'Status') {
        if ((git config --bool core.sparseCheckout) -eq 'true') {
            throw 'Sparse checkout manages skip-worktree flags in this clone.'
        }
        $flag = '--no-skip-worktree'
        if ($Action -eq 'Hide') {
            git diff --cached --quiet -- @paths
            if ($LASTEXITCODE -ne 0) { throw 'Check staged changes before hiding these files.' }
            foreach ($path in $paths) {
                if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing file $path" }
            }
            $flag = '--skip-worktree'
        }
        git update-index $flag -- @paths
        if ($LASTEXITCODE -ne 0) { throw 'Could not change local Git flags.' }
    }
    Write-Output 'S = hidden locally, H = tracked normally'
    git ls-files -t --error-unmatch -- @paths
    if ($LASTEXITCODE -ne 0) { throw 'Check tracked file paths.' }
}
finally {
    Pop-Location
}
