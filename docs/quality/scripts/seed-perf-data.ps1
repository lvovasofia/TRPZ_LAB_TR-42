# Q4 (#83): test data for the performance check (Q5).
# Creates a test user and fills their recipe catalog through the public API.
# The server must already be running with a SEPARATE test database (MEALPLANNER_DB).
#
# Usage (from the repository root, in a second terminal):
#   powershell -ExecutionPolicy Bypass -File docs\quality\scripts\seed-perf-data.ps1
#
# Parameters can be changed, e.g. -Count 1000 -BaseUrl http://localhost:5208

param(
    [string]$BaseUrl  = "http://localhost:5208",
    [string]$Email    = "perf-user@example.com",
    [string]$Password = "PerfTest123",
    [int]$Count       = 1000
)

$ErrorActionPreference = "Stop"

function Send-Json {
    param([string]$Method, [string]$Path, $Body, $Session)
    $json  = $Body | ConvertTo-Json -Depth 5 -Compress
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($json)
    Invoke-RestMethod -Method $Method -Uri "$BaseUrl$Path" `
        -ContentType "application/json; charset=utf-8" `
        -Body $bytes -WebSession $Session
}

$session = New-Object Microsoft.PowerShell.Commands.WebRequestSession

# 1. Register the test user (if it already exists, the server returns 400 - that's fine).
try {
    Send-Json -Method Post -Path "/api/auth/register" -Session $session `
        -Body @{ email = $Email; password = $Password } | Out-Null
    Write-Host "Registered user $Email"
}
catch {
    Write-Host "User $Email already exists (or registration refused) - continuing with login"
}

# 2. Log in: the auth cookie is stored in $session.
Send-Json -Method Post -Path "/api/auth/login" -Session $session `
    -Body @{ email = $Email; password = $Password } | Out-Null
Write-Host "Logged in as $Email"

# 3. Which recipes the user already has (the script can be re-run safely).
# Note: in Windows PowerShell 5.1 Invoke-RestMethod returns a JSON array as ONE
# pipeline object, so the result is stored in a variable first and then counted.
$existing = Invoke-RestMethod -Method Get -Uri "$BaseUrl/api/recipes" -WebSession $session
$names = @{}
foreach ($r in $existing) { if ($r -and $r.name) { $names[$r.name] = $true } }
Write-Host "Recipes before: $($names.Count)"

# 4. Create the missing recipes "Perf recipe 0001" ... "Perf recipe NNNN", 3 ingredients each.
$created = 0
for ($i = 1; $i -le $Count; $i++) {
    $name = "Perf recipe {0:D4}" -f $i
    if ($names.ContainsKey($name)) { continue }
    $body = @{
        name        = $name
        ingredients = @(
            @{ name = "flour"; quantity = 0.5; unit = "kg" },
            @{ name = "milk";  quantity = 250; unit = "ml" },
            @{ name = "eggs";  quantity = 2;   unit = "pcs" }
        )
    }
    Send-Json -Method Post -Path "/api/recipes" -Session $session -Body $body | Out-Null
    $created++
    if ($i % 100 -eq 0) { Write-Host "  ... $i / $Count" }
}

# 5. Check the result through the same operation that will be measured.
$after = Invoke-RestMethod -Method Get -Uri "$BaseUrl/api/recipes" -WebSession $session
$afterCount = ($after | Measure-Object).Count
Write-Host "Created now: $created"
Write-Host "Recipes after (GET /api/recipes): $afterCount"

if ($afterCount -ne $Count) {
    Write-Error "Expected $Count recipes, got $afterCount"
    exit 1
}
Write-Host "OK: test user $Email has $Count recipes"