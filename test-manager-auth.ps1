param(
    [Parameter(Mandatory = $true)]
    [string]$UserName,

    [Parameter(Mandatory = $true)]
    [long]$CompanyId,

    [string]$BaseUrl = "http://localhost:5179"
)

$password = $env:AGILIUM_TEST_MANAGER_PASSWORD
if ([string]::IsNullOrWhiteSpace($password)) {
    Write-Error "AGILIUM_TEST_MANAGER_PASSWORD nao esta configurada neste processo."
    exit 2
}

$health = Invoke-WebRequest -UseBasicParsing -SkipHttpErrorCheck `
    -Uri "$BaseUrl/health/live"
Write-Output "HEALTH_STATUS=$($health.StatusCode)"

$body = @{
    application = "MANAGER"
    userName = $UserName
    password = $password
    companyId = $CompanyId
} | ConvertTo-Json -Compress

$response = Invoke-WebRequest -UseBasicParsing -SkipHttpErrorCheck `
    -Method Post `
    -Uri "$BaseUrl/api/v1/auth/login" `
    -ContentType "application/json" `
    -Body $body

Write-Output "LOGIN_STATUS=$($response.StatusCode)"

$result = $null
try {
    $result = $response.Content | ConvertFrom-Json
} catch {
}

if ($response.StatusCode -eq 200) {
    $hasToken = -not [string]::IsNullOrWhiteSpace(
        [string]$result.accessToken)
    Write-Output "JWT_ISSUED=$($hasToken)"
    exit $(if ($hasToken) { 0 } else { 1 })
}

if (-not [string]::IsNullOrWhiteSpace([string]$result.errorCode)) {
    Write-Output "LOGIN_ERROR=$($result.errorCode)"
}

exit 1
