# Asks which store branches should receive commits pushed to main.
# Commits are built without a checkout, so the open Unity project is not disturbed.
# It never pushes and never blocks the push of main.

$SourceBranch = 'main'
$TargetBranches = @('myket', 'cafebazaar', 'Direct_Android')

$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
Remove-Item Env:GIT_EXEC_PATH -ErrorAction SilentlyContinue

function Find-Git {
    $candidates = @('git')
    $candidates += "$env:ProgramFiles\Git\cmd\git.exe"
    $candidates += Get-ChildItem "$env:LOCALAPPDATA\Fork\gitInstance\*\bin\git.exe" -ErrorAction SilentlyContinue |
        ForEach-Object { $_.FullName }

    foreach ($candidate in $candidates) {
        $text = & $candidate --version 2>$null
        if ($text -match '(\d+)\.(\d+)' -and ([int]$Matches[1] -gt 2 -or ([int]$Matches[1] -eq 2 -and [int]$Matches[2] -ge 40))) {
            return $candidate
        }
    }
    return $null
}

function Invoke-Git {
    param([string[]]$GitArgs)
    $output = & $script:Git @GitArgs 2>$null
    return [pscustomobject]@{ Code = $LASTEXITCODE; Lines = @($output) }
}

function Get-CommitsToOffer {
    param([string]$Target, [string]$From, [string]$To)

    # git cherry marks commits whose patch already exists on the target with "-".
    $cherry = Invoke-Git @('cherry', "refs/heads/$Target", $To, $From)
    $commits = @()
    foreach ($line in $cherry.Lines) {
        if ($line -notmatch '^\+ ([0-9a-f]+)') { continue }
        $sha = $Matches[1]
        $alreadyPicked = Invoke-Git @('log', '-1', '--format=%H', '-F', "--grep=cherry picked from commit $sha", "refs/heads/$Target")
        if ($alreadyPicked.Lines.Count -eq 0) { $commits += $sha }
    }
    return $commits
}

function Copy-CommitsToBranch {
    param([string]$Target, [string[]]$Commits)

    $checkedOut = (Invoke-Git @('symbolic-ref', '--quiet', '--short', 'HEAD')).Lines
    if ($checkedOut -contains $Target) {
        return "SKIPPED: $Target is checked out. Switch to another branch and copy manually."
    }

    $startTip = (Invoke-Git @('rev-parse', "refs/heads/$Target")).Lines[0]
    $behind = Invoke-Git @('rev-list', '--count', "refs/heads/$Target..refs/remotes/origin/$Target")
    if ($behind.Code -eq 0 -and [int]$behind.Lines[0] -gt 0) {
        return "SKIPPED: $Target is behind origin/$Target. Pull it first."
    }

    $tip = $startTip
    foreach ($sha in $Commits) {
        $short = $sha.Substring(0, 8)
        $parent = (Invoke-Git @('rev-parse', "$sha^")).Lines[0]
        $merge = Invoke-Git @('merge-tree', '--write-tree', "--merge-base=$parent", $tip, $sha)
        if ($merge.Code -ne 0) {
            return "CONFLICT: $Target unchanged. Commit $short needs a manual cherry-pick."
        }

        $info = (Invoke-Git @('log', '-1', '--format=%an%x00%ae%x00%aI', $sha)).Lines[0] -split "`0"
        $body = ((Invoke-Git @('log', '-1', '--format=%B', $sha)).Lines -join "`n").TrimEnd()
        $messageFile = [IO.Path]::GetTempFileName()
        [IO.File]::WriteAllText($messageFile, "$body`n`n(cherry picked from commit $sha)`n", (New-Object System.Text.UTF8Encoding($false)))

        $env:GIT_AUTHOR_NAME = $info[0]
        $env:GIT_AUTHOR_EMAIL = $info[1]
        $env:GIT_AUTHOR_DATE = $info[2]
        $created = Invoke-Git @('commit-tree', $merge.Lines[0], '-p', $tip, '-F', $messageFile)
        Remove-Item $messageFile -ErrorAction SilentlyContinue
        Remove-Item Env:GIT_AUTHOR_NAME, Env:GIT_AUTHOR_EMAIL, Env:GIT_AUTHOR_DATE -ErrorAction SilentlyContinue

        if ($created.Code -ne 0) {
            return "FAILED: $Target unchanged. Could not create a commit for $short."
        }
        $tip = $created.Lines[0]
    }

    # The branch moves only after every commit succeeded, and only if nothing else moved it.
    $update = Invoke-Git @('update-ref', '-m', 'cherry-pick prompt', "refs/heads/$Target", $tip, $startTip)
    if ($update.Code -ne 0) { return "FAILED: $Target could not be updated." }
    return "OK: $Target received $($Commits.Count) commit(s). Push it from Fork when ready."
}

function Show-SelectionDialog {
    param([string[]]$CommitLines, [string[]]$Branches)

    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing

    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'Cherry-pick from main?'
    $form.Size = New-Object System.Drawing.Size(640, 460)
    $form.StartPosition = 'CenterScreen'
    $form.TopMost = $true

    $commitsBox = New-Object System.Windows.Forms.TextBox
    $commitsBox.Multiline = $true
    $commitsBox.ReadOnly = $true
    $commitsBox.ScrollBars = 'Both'
    $commitsBox.WordWrap = $false
    $commitsBox.Location = New-Object System.Drawing.Point(12, 12)
    $commitsBox.Size = New-Object System.Drawing.Size(600, 220)
    $commitsBox.Text = $CommitLines -join "`r`n"

    $branchList = New-Object System.Windows.Forms.CheckedListBox
    $branchList.CheckOnClick = $true
    $branchList.Location = New-Object System.Drawing.Point(12, 244)
    $branchList.Size = New-Object System.Drawing.Size(600, 110)
    foreach ($branch in $Branches) { [void]$branchList.Items.Add($branch) }

    $apply = New-Object System.Windows.Forms.Button
    $apply.Text = 'Cherry-pick'
    $apply.Location = New-Object System.Drawing.Point(420, 372)
    $apply.Size = New-Object System.Drawing.Size(100, 32)
    $apply.DialogResult = 'OK'

    $skip = New-Object System.Windows.Forms.Button
    $skip.Text = 'No'
    $skip.Location = New-Object System.Drawing.Point(530, 372)
    $skip.Size = New-Object System.Drawing.Size(82, 32)
    $skip.DialogResult = 'Cancel'

    $form.Controls.AddRange(@($commitsBox, $branchList, $apply, $skip))
    $form.AcceptButton = $apply
    $form.CancelButton = $skip

    if ($form.ShowDialog() -ne 'OK') { return @() }
    return @($branchList.CheckedItems | ForEach-Object { [string]$_ })
}

function Show-Results {
    param([string[]]$Results)
    if ($env:CHERRY_PROMPT_TEST_TARGETS) { return }
    Add-Type -AssemblyName System.Windows.Forms
    [void][System.Windows.Forms.MessageBox]::Show(($Results -join "`r`n`r`n"), 'Cherry-pick result')
}

$script:Git = Find-Git
if (-not $script:Git) {
    Write-Host 'cherry-pick prompt: Git 2.40 or newer was not found; skipped.'
    exit 0
}

$zeroSha = '0' * 40
$stdin = [Console]::In.ReadToEnd()
foreach ($line in ($stdin -split "`r?`n")) {
    $parts = $line -split ' '
    if ($parts.Count -ne 4) { continue }
    if ($parts[0] -ne "refs/heads/$SourceBranch" -or $parts[2] -ne "refs/heads/$SourceBranch") { continue }
    if ($parts[1] -eq $zeroSha -or $parts[3] -eq $zeroSha) { continue }

    $from = $parts[3]
    $to = $parts[1]
    if ((Invoke-Git @('cat-file', '-e', "$from^{commit}")).Code -ne 0) {
        Write-Host 'cherry-pick prompt: remote commit is not available locally; skipped.'
        continue
    }

    $commitLines = (Invoke-Git @('log', '--no-merges', '--reverse', '--format=%h  %s', "$from..$to")).Lines
    if ($commitLines.Count -eq 0) { continue }

    if ($env:CHERRY_PROMPT_TEST_TARGETS) {
        $selected = $env:CHERRY_PROMPT_TEST_TARGETS -split ','
    } else {
        $available = @($TargetBranches | Where-Object { (Invoke-Git @('rev-parse', '--verify', '--quiet', "refs/heads/$_")).Code -eq 0 })
        $selected = Show-SelectionDialog -CommitLines $commitLines -Branches $available
    }
    if ($selected.Count -eq 0) { continue }

    $results = @()
    foreach ($target in $selected) {
        $commits = @(Get-CommitsToOffer -Target $target -From $from -To $to)
        if ($commits.Count -eq 0) {
            $results += "NOTHING TO DO: $target already has these commits."
        } else {
            $results += Copy-CommitsToBranch -Target $target -Commits $commits
        }
    }
    $results | ForEach-Object { Write-Host "cherry-pick prompt: $_" }
    Show-Results -Results $results
}
exit 0
