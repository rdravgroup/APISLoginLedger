#!/usr/bin/env pwsh
# PowerShell pre-commit hook to detect common secret patterns in staged files.

$staged = git diff --cached --name-only --diff-filter=ACM
if (-not $staged) { exit 0 }

$patterns = @(
  '(?i)sk_live_','(?i)sk_test_','(?i)pk_live_','(?i)pk_test_','(?i)whsec_',
  '(?i)password','(?i)pwd=','(?i)api_key','(?i)secret_key','KeySecret','WebhookSecret'
)

foreach ($file in $staged) {
  if (Test-Path $file) {
    $content = git show :$file
    foreach ($p in $patterns) {
      if ($content -match $p) {
        Write-Host "[pre-commit] Potential secret detected in $file (pattern: $p)" -ForegroundColor Red
        Write-Host "Remove the secret, use environment variables or user-secrets, or abort the commit."
        exit 1
      }
    }
  }
}

exit 0
