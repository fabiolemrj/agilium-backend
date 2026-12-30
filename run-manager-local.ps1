$ErrorActionPreference = "Stop"

$secureConnectionString = Read-Host `
    "Paste the full MySQL connection string including Database=... (hidden; no quotes/backticks)" `
    -AsSecureString
$connectionStringPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR(
    $secureConnectionString)
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
$keyBytes = New-Object byte[] 32
$randomNumberGenerator = [System.Security.Cryptography.RandomNumberGenerator]::Create()

try {
    $connectionString =
        [Runtime.InteropServices.Marshal]::PtrToStringBSTR($connectionStringPointer).Trim()
    if ($connectionString.StartsWith('"') -or $connectionString.StartsWith("'") `
        -or $connectionString.StartsWith('```')) {
        throw "Paste the connection string contents only; do not include quotes or Markdown fences."
    }
    if ($connectionString -notmatch '(?i)(^|;)\s*(database|initial catalog)\s*=') {
        throw "The MySQL connection string must include Database=..."
    }
    if ($connectionString -notmatch '(?i)(^|;)\s*(server|host)\s*=') {
        throw "The MySQL connection string must include Server=..."
    }

    $env:AGILIUM_LEGACY_MYSQL_CONNECTION_STRING = $connectionString
    $env:AGILIUM_LEGACY_LICENSE_VALIDATION_ENABLED = "true"
    $randomNumberGenerator.GetBytes($keyBytes)
    $env:AGILIUM_JWT_SIGNING_KEY = [Convert]::ToBase64String($keyBytes)
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    Set-Location (Join-Path $PSScriptRoot "Agilium.Manager.API")
    dotnet run --no-build
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($connectionStringPointer)
    $secureConnectionString.Dispose()
    $randomNumberGenerator.Dispose()
    [Array]::Clear($keyBytes, 0, $keyBytes.Length)
    Remove-Item Env:\AGILIUM_LEGACY_MYSQL_CONNECTION_STRING `
        -ErrorAction SilentlyContinue
    Remove-Item Env:\AGILIUM_LEGACY_LICENSE_VALIDATION_ENABLED `
        -ErrorAction SilentlyContinue
    Remove-Item Env:\AGILIUM_JWT_SIGNING_KEY -ErrorAction SilentlyContinue
    if ([string]::IsNullOrWhiteSpace($previousEnvironment)) {
        Remove-Item Env:\ASPNETCORE_ENVIRONMENT -ErrorAction SilentlyContinue
    } else {
        $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    }
}
