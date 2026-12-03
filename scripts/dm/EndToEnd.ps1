# The e2e command of scripts/dm.ps1, which dot-sources this file.

# The API the way the end-to-end suite meets it in CI: this tree's build, with rate limiting
# off. One page load is a dozen and more API requests against a budget of a hundred per
# address per minute, so under the limits the suite fails on 429s that read like stale
# selectors. CI switches them off with a compose overlay written in the e2e job of
# .github/workflows/dotnet.yml; this writes the same switch into a temporary file rather
# than into docker/, whose files are the set that gets deployed.
#
# The overlay also raises the processor of the API and of PostgreSQL to 4: six browsers at
# once saturate the one CPU of the production limits, and the suite fails on slowness that is
# no defect. Never in docker-compose.yml, and not in CI, which runs one worker.
#
# Only these two are recreated, PostgreSQL first and healthy, since the API warms its queries
# on it. The next "start" recreates both without the overlay, which is how the limits come
# back. The preview origin the CI overlay lets in needs nothing here: the local stack runs
# Development, where the API admits both development ports. scripts/check-e2e-stand.sh reads
# the same variable off the container before the pre-push hook runs the suite.
function Start-EndToEndStand {
    Write-Host ""
    Write-Host "DM3 E2E" -ForegroundColor Cyan
    Write-Host ""

    # The commit the image is built on, written into the container for
    # scripts/check-e2e-stand.sh: nothing rebuilds the API after this, so a server change
    # committed later would be pushed without the suite ever meeting it.
    $sourceCommit = & git -C $ProjectRoot rev-parse HEAD 2>$null
    if (-not $sourceCommit) { $sourceCommit = "unknown" }

    $overlay = Join-Path ([System.IO.Path]::GetTempPath()) "dm3-e2e-overlay.yml"
    Set-Content -Path $overlay -Encoding ASCII -Value @(
        "services:",
        "  dmapi:",
        "    environment:",
        "      DM_RateLimiting__Enabled: `"false`"",
        "      E2E_SOURCE_COMMIT: `"$sourceCommit`"",
        "    deploy:",
        "      resources:",
        "        limits:",
        "          cpus: '4'",
        "  postgres:",
        "    deploy:",
        "      resources:",
        "        limits:",
        "          cpus: '4'"
    )

    Push-Location $DockerDir
    try {
        $compose = "compose -f docker-compose.yml -f `"$overlay`" up -d --no-deps --wait"
        if (-not (Invoke-Step -Label "PostgreSQL for e2e" -Command $script:DockerPath -Arguments "$compose postgres")) {
            Write-Host "    Logs: powershell -File .\scripts\dm.ps1 logs dm-pg" -ForegroundColor DarkGray
            exit 1
        }
        if (-not (Invoke-Step -Label "API for e2e" -Command $script:DockerPath -Arguments "$compose --build dmapi")) {
            Write-Host "    Logs: powershell -File .\scripts\dm.ps1 logs dm-api" -ForegroundColor DarkGray
            exit 1
        }
    } finally {
        Pop-Location
        Remove-Item -Path $overlay -ErrorAction SilentlyContinue
    }

    # Healthy says the API is alive, ready says its home page is warm: a cold one fails the
    # first tests of the suite.
    $apiUrl = (Get-Addresses)["API"]
    $apiWarm = Wait-SimpleStep -Label "API warm" -TimeoutSeconds 90 -Check {
        $checkResult = curl.exe -s --max-time 5 -o NUL -w "%{http_code}" "$apiUrl/_ready" 2>$null
        return $checkResult -eq "200"
    }
    if (-not $apiWarm) {
        Write-Host "  The API is up but did not become ready at $apiUrl/_ready" -ForegroundColor Red
        Write-Host "    Logs: powershell -File .\scripts\dm.ps1 logs dm-api" -ForegroundColor DarkGray
        exit 1
    }

    Write-Host ""
    Write-Host "Ready!" -ForegroundColor Green
    Write-Host ""
    Write-Host "  Rate limiting is off until the next start."
    Write-Host "  Suite: npm --prefix `"$ProjectRoot\src\DM.Web.Client`" run test:e2e:fast"
    Write-Host ""
}
