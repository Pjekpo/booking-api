<#
  setup-azure.ps1
  One-time Azure setup for Booking API: resource group, free Azure SQL database, App Service (Linux, .NET 10),
  app settings, and a GitHub Actions identity that signs in with OIDC. If the GitHub CLI (gh) is signed in,
  it also sets the repo's secrets and variables and starts the deploy.

  Run after `az login`, from the repo folder:
      powershell -ExecutionPolicy Bypass -File .\scripts\setup-azure.ps1

  Safe to re-run: existing resources are reused, the JWT key and admin password are kept,
  and the SQL admin password is reset so every connection string stays in step.

  Azure sometimes stops a region taking new resources (RegionDoesNotAllowProvisioning, or no free quota).
  When that happens the script moves on to the next region in the list, and puts the web app in the
  same region as the database. Azure keeps the name of a refused attempt for a while, so resources
  created in a fallback region get the region added to their name (sql-booking-api-pjekpo-ukwest).
#>
param(
    [string]$Suffix = "pjekpo",
    [string]$Location = "uksouth",
    # Nearest first: UK, then Europe, then North America. A new subscription is often shut out of the
    # busiest regions, and the only way to find an open one is to try creating there.
    [string[]]$FallbackRegions = @(
        "ukwest", "northeurope", "westeurope", "swedencentral", "francecentral", "germanywestcentral",
        "norwayeast", "switzerlandnorth", "italynorth", "polandcentral", "spaincentral",
        "canadacentral", "centralus", "northcentralus", "eastus", "eastus2", "westus2", "westus3", "southcentralus"
    ),
    [string]$AdminEmail = "praiseekpo2@gmail.com",
    [string]$GitHubRepo = "Pjekpo/booking-api"
)

$ErrorActionPreference = "Stop"

$ResourceGroup  = "rg-booking-api"
$PlanBase       = "plan-booking-api"
$AppName        = "booking-api-$Suffix"
$SqlServerBase  = "sql-booking-api-$Suffix"
$Database       = "BookingDb"
$SqlAdmin       = "bookingadmin"
$IdentityName   = "github-booking-api"
$CredentialName = "github-production"

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

# Runs az and stops the script if it fails (az prints the reason).
function Invoke-Az {
    $output = & az @args
    if ($LASTEXITCODE -ne 0) {
        throw "Stopped: 'az $($args[0]) $($args[1]) $($args[2])' failed. The reason is printed above."
    }
    return $output
}

# Runs az with JSON output and returns PowerShell objects.
function Get-AzJson {
    $json = (Invoke-Az @args -o json) | Out-String
    if ([string]::IsNullOrWhiteSpace($json)) { return @() }
    return ($json | ConvertFrom-Json)
}

# Letters and digits only, so values survive being passed through az.cmd untouched.
function New-Secret([int]$Length) {
    $chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789".ToCharArray()
    $bytes = New-Object byte[] $Length
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    $rng.Dispose()
    return -join ($bytes | ForEach-Object { $chars[$_ % $chars.Length] })
}

# Runs an az create command without stopping, so a refused region can be retried somewhere else.
function Invoke-AzCreate {
    $ErrorActionPreference = "Continue"
    $output = & az @args 2>&1
    $exitCode = $LASTEXITCODE
    $text = ($output | ForEach-Object { "$_" }) -join [Environment]::NewLine
    return [pscustomobject]@{ Ok = ($exitCode -eq 0); Text = $text }
}

# True when Azure refused because of the region (capacity or free quota), not because of our input.
function Test-RegionRefused([string]$Text) {
    return $Text -match ("RegionDoesNotAllowProvisioning|InvalidResourceLocation|not accepting creation|" +
        "locationineligible|not accepting new customers|ProvisioningDisabled|Provisioning is restricted|" +
        "additional quota|LocationNotAvailableForResourceType|is not available in (the )?(location|region)")
}

# The first-choice region keeps the plain name; fallback regions add the region, e.g. plan-booking-api-ukwest.
function Get-RegionalName([string]$Base, [string]$Region) {
    if ($Region -eq $Location) { return $Base }
    return "$Base-$Region"
}

# Finds our resource (plain or regional name) in a list returned by az.
function Find-Ours($Items, [string]$Base) {
    return $Items | Where-Object { $_.name -eq $Base -or $_.name -like "$Base-*" } | Select-Object -First 1
}

function Test-GitHubCli {
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { return $false }
    $ErrorActionPreference = "Continue"
    & gh auth status *> $null
    return ($LASTEXITCODE -eq 0)
}

# ---------------------------------------------------------------------------------------------
Write-Step "Checking your Azure sign-in"
$account = Get-AzJson account show
$SubscriptionId = $account.id
$TenantId = $account.tenantId
Write-Host "Subscription: $($account.name) ($SubscriptionId)"
$Regions = @($Location) + @($FallbackRegions | Where-Object { $_ -ne $Location })
Write-Host "This creates or reuses, in $Location (or the nearest of $($FallbackRegions.Count) other regions that accepts new resources):"
Write-Host "  - resource group $ResourceGroup"
Write-Host "  - SQL server $SqlServerBase with the free database $Database (pauses at the free limit instead of billing)"
Write-Host "  - App Service plan $PlanBase (Linux, free F1) and web app $AppName"
Write-Host "    (in a fallback region the server and plan names end with the region, e.g. -ukwest)"
Write-Host "  - app registration $IdentityName for GitHub Actions (Contributor on $ResourceGroup only)"
$answer = Read-Host "Continue? (y/n)"
if ($answer -notmatch '^(y|yes)$') {
    Write-Host "Stopped. Nothing was created."
    exit 1
}

Write-Step "Registering the SQL and Web providers (the first time can take a few minutes)"
Invoke-Az provider register --namespace Microsoft.Sql --wait
Invoke-Az provider register --namespace Microsoft.Web --wait

Write-Step "Resource group $ResourceGroup"
Invoke-Az group create --name $ResourceGroup --location $Location -o none
$ResourceGroupId = Invoke-Az group show --name $ResourceGroup --query id -o tsv

# ---------------------------------------------------------------------------------------------
Write-Step "Azure SQL server"
$SqlPassword = "Bk7" + (New-Secret 21)
$servers = Get-AzJson sql server list --resource-group $ResourceGroup
$existingServer = Find-Ours $servers $SqlServerBase
if ($existingServer) {
    $SqlServer = $existingServer.name
    $Region = $existingServer.location
    Write-Host "$SqlServer already exists in $Region. Setting a new admin password so the connection strings below are current."
    Invoke-Az sql server update --resource-group $ResourceGroup --name $SqlServer --admin-password $SqlPassword -o none
}
else {
    $Region = $null
    foreach ($candidate in $Regions) {
        $SqlServer = Get-RegionalName $SqlServerBase $candidate
        Write-Host "Creating $SqlServer in $candidate (about a minute)..."
        $result = Invoke-AzCreate sql server create --resource-group $ResourceGroup --name $SqlServer --location $candidate `
            --admin-user $SqlAdmin --admin-password $SqlPassword -o none
        if ($result.Ok) { $Region = $candidate; break }
        if (Test-RegionRefused $result.Text) {
            Write-Host "  $candidate isn't accepting new SQL servers right now. Trying the next region." -ForegroundColor Yellow
            continue
        }
        Write-Host $result.Text -ForegroundColor Red
        throw "Stopped: creating the SQL server failed (reason above). If the name is taken, re-run with -Suffix <something-else>."
    }
    if (-not $Region) {
        throw ("None of these regions accepted a new SQL server for this subscription: $($Regions -join ', '). " +
            "Check https://aka.ms/sqlcapacity, then re-run with -Location <region>.")
    }
}
Write-Host "SQL server: $SqlServer (region: $Region)"

# 0.0.0.0 is Azure's shorthand for "services inside Azure", which lets the web app connect.
Invoke-Az sql server firewall-rule create --resource-group $ResourceGroup --server $SqlServer `
    --name AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none

Write-Step "Free Azure SQL database $Database"
$databases = Get-AzJson sql db list --resource-group $ResourceGroup --server $SqlServer
if ($databases.name -contains $Database) {
    Write-Host "Already exists."
}
else {
    Invoke-Az sql db create --resource-group $ResourceGroup --server $SqlServer --name $Database `
        --edition GeneralPurpose --family Gen5 --capacity 2 --compute-model Serverless `
        --use-free-limit true --free-limit-exhaustion-behavior AutoPause -o none
}

$ConnectionString = "Server=tcp:$SqlServer.database.windows.net,1433;Initial Catalog=$Database;" +
    "User ID=$SqlAdmin;Password=$SqlPassword;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"

# ---------------------------------------------------------------------------------------------
Write-Step "App Service plan (Linux, free F1)"
$plans = Get-AzJson appservice plan list --resource-group $ResourceGroup
$existingPlan = Find-Ours $plans $PlanBase
if ($existingPlan) {
    $PlanName = $existingPlan.name
    Write-Host "$PlanName already exists in $($existingPlan.location)."
}
else {
    # Same region as the database first, so the app and database sit close together.
    $appRegions = @($Region) + @($Regions | Where-Object { $_ -ne $Region })
    $planRegion = $null
    foreach ($candidate in $appRegions) {
        $PlanName = Get-RegionalName $PlanBase $candidate
        Write-Host "Creating $PlanName in $candidate..."
        $result = Invoke-AzCreate appservice plan create --resource-group $ResourceGroup --name $PlanName --location $candidate `
            --is-linux --sku F1 -o none
        if ($result.Ok) { $planRegion = $candidate; break }
        if (Test-RegionRefused $result.Text) {
            Write-Host "  $candidate can't take a free Linux plan right now. Trying the next region." -ForegroundColor Yellow
            continue
        }
        Write-Host $result.Text -ForegroundColor Red
        throw "Stopped: creating the App Service plan failed (reason above)."
    }
    if (-not $planRegion) {
        throw "None of these regions accepted a free Linux App Service plan: $($appRegions -join ', ')."
    }
}

Write-Step "Web app $AppName (.NET 10 on Linux)"
$apps = Get-AzJson webapp list --resource-group $ResourceGroup
if ($apps.name -contains $AppName) {
    Write-Host "Already exists."
}
else {
    # Older Azure CLI versions don't list .NET 10. In that case create the app on the newest .NET the CLI
    # knows, then pin .NET 10 below (that step doesn't depend on the CLI's list).
    # Newer CLIs return objects whose "config" field (e.g. DOTNETCORE:10.0) goes straight to --runtime;
    # older ones return plain strings. Handle both.
    $runtimes = @(Get-AzJson webapp list-runtimes --os linux)
    $runtimeNames = @($runtimes | ForEach-Object {
        if ($_ -is [string]) { $_ }
        elseif ($_.PSObject.Properties.Name -contains "config") { [string]$_.config }
        else { ($_ | ConvertTo-Json -Compress) }
    })
    $dotnetRuntimes = @($runtimeNames | ForEach-Object {
        if ($_ -match 'DOTNETCORE[:|]\d+(\.\d+)?') { $Matches[0] }
    } | Select-Object -Unique)
    $createRuntime = $dotnetRuntimes | Where-Object { $_ -match '^DOTNETCORE[:|]10' } | Select-Object -First 1
    if (-not $createRuntime) {
        $createRuntime = $dotnetRuntimes |
            Sort-Object { try { [version](($_ -split '[:|]')[1]) } catch { [version]"0.0" } } -Descending |
            Select-Object -First 1
        if (-not $createRuntime) {
            Write-Host "Runtimes your Azure CLI returned: $(($runtimeNames | Select-Object -First 8) -join ', ')"
            throw "Your Azure CLI lists no .NET runtimes for Linux. Run 'az upgrade', then re-run this script."
        }
        $cliVersion = (Get-AzJson version).'azure-cli'
        Write-Host "Your Azure CLI ($cliVersion) only lists up to $createRuntime, so the app starts on that and is switched to .NET 10 next."
    }
    Write-Host "Creating with $createRuntime. If the name is taken, re-run with -Suffix <something-else>."
    $runtimeArg = $createRuntime
    if ($createRuntime -match '\|') {
        # Old CLI format (DOTNETCORE|8.0): pass it via a file so az.cmd doesn't read "|" as a pipe.
        $runtimeFile = Join-Path ([System.IO.Path]::GetTempPath()) "booking-api-runtime.txt"
        [System.IO.File]::WriteAllText($runtimeFile, $createRuntime)
        $runtimeArg = "@$runtimeFile"
    }
    Invoke-Az webapp create --resource-group $ResourceGroup --plan $PlanName --name $AppName --runtime $runtimeArg -o none
    if ($runtimeFile) { Remove-Item $runtimeFile }
}

# Pin .NET 10 and the startup command. The value goes in through a file (az reads @file) because the "|"
# in DOTNETCORE|10.0 would otherwise be treated as a pipe by az.cmd.
$fxFile = Join-Path ([System.IO.Path]::GetTempPath()) "booking-api-linux-fx-version.txt"
[System.IO.File]::WriteAllText($fxFile, "DOTNETCORE|10.0")
Invoke-Az webapp config set --resource-group $ResourceGroup --name $AppName --linux-fx-version "@$fxFile" `
    --startup-file "dotnet BookingApi.Api.dll" -o none
Remove-Item $fxFile
$fxVersion = Invoke-Az webapp config show --resource-group $ResourceGroup --name $AppName --query linuxFxVersion -o tsv
Write-Host "Runtime: $fxVersion"
Invoke-Az webapp update --resource-group $ResourceGroup --name $AppName --https-only true -o none

Write-Step "App settings and connection string"
$settings = Get-AzJson webapp config appsettings list --resource-group $ResourceGroup --name $AppName
$JwtKey = ($settings | Where-Object { $_.name -eq "Jwt__SigningKey" } | Select-Object -First 1).value
if (-not $JwtKey) { $JwtKey = New-Secret 64 }
$AdminPassword = ($settings | Where-Object { $_.name -eq "Admin__Password" } | Select-Object -First 1).value
if (-not $AdminPassword) { $AdminPassword = "Ad9" + (New-Secret 17) }

Invoke-Az webapp config connection-string set --resource-group $ResourceGroup --name $AppName `
    --connection-string-type SQLAzure --settings "BookingDb=$ConnectionString" -o none
Invoke-Az webapp config appsettings set --resource-group $ResourceGroup --name $AppName --settings `
    "Jwt__SigningKey=$JwtKey" `
    "Admin__Email=$AdminEmail" `
    "Admin__Password=$AdminPassword" `
    "Cors__AllowedOrigins__0=https://coach4improvement.co.uk" `
    "Cors__AllowedOrigins__1=http://localhost:5173" -o none

# ---------------------------------------------------------------------------------------------
Write-Step "GitHub Actions identity $IdentityName (OIDC: no stored Azure passwords)"
$registrations = @(Get-AzJson ad app list --display-name $IdentityName)
$ClientId = if ($registrations.Count -gt 0) { $registrations[0].appId } else { $null }
if (-not $ClientId) {
    $ClientId = Invoke-Az ad app create --display-name $IdentityName --query appId -o tsv
}

$principals = @(Get-AzJson ad sp list --filter "appId eq '$ClientId'")
if ($principals.Count -eq 0) {
    Invoke-Az ad sp create --id $ClientId -o none
}
$PrincipalId = Invoke-Az ad sp show --id $ClientId --query id -o tsv

$assignments = @(Get-AzJson role assignment list --assignee $PrincipalId --scope $ResourceGroupId --role Contributor)
if ($assignments.Count -eq 0) {
    for ($attempt = 1; $attempt -le 6; $attempt++) {
        & az role assignment create --assignee-object-id $PrincipalId --assignee-principal-type ServicePrincipal `
            --role Contributor --scope $ResourceGroupId -o none
        if ($LASTEXITCODE -eq 0) { break }
        if ($attempt -eq 6) { throw "Couldn't give $IdentityName access to $ResourceGroup." }
        Write-Host "The new identity isn't ready yet, retrying in 15 seconds..."
        Start-Sleep -Seconds 15
    }
}

# GitHub can present the repo in two subject formats: by name, or with the account and repo IDs
# (repo:Owner@123/repo@456:...). Register both so the sign-in matches whichever GitHub sends.
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$repoInfo = Invoke-RestMethod -Uri "https://api.github.com/repos/$GitHubRepo" -Headers @{ "User-Agent" = "booking-api-setup" }
$subjects = [ordered]@{
    $CredentialName         = "repo:$($repoInfo.full_name):environment:production"
    "$CredentialName-ids"   = "repo:$($repoInfo.owner.login)@$($repoInfo.owner.id)/$($repoInfo.name)@$($repoInfo.id):environment:production"
}

$credentials = @(Get-AzJson ad app federated-credential list --id $ClientId)
foreach ($credName in $subjects.Keys) {
    if ($credentials.name -contains $credName) { continue }
    $credentialFile = Join-Path ([System.IO.Path]::GetTempPath()) "booking-api-federated-credential.json"
    $credentialJson = @{
        name      = $credName
        issuer    = "https://token.actions.githubusercontent.com"
        subject   = $subjects[$credName]
        audiences = @("api://AzureADTokenExchange")
    } | ConvertTo-Json
    [System.IO.File]::WriteAllText($credentialFile, $credentialJson)
    Invoke-Az ad app federated-credential create --id $ClientId --parameters "@$credentialFile" -o none
    Remove-Item $credentialFile
    Write-Host "Added sign-in for $($subjects[$credName])"
}

# ---------------------------------------------------------------------------------------------
$secrets = [ordered]@{
    AZURE_CLIENT_ID             = $ClientId
    AZURE_TENANT_ID             = $TenantId
    AZURE_SUBSCRIPTION_ID       = $SubscriptionId
    AZURE_SQL_CONNECTION_STRING = $ConnectionString
}
$variables = [ordered]@{
    AZURE_RESOURCE_GROUP = $ResourceGroup
    AZURE_SQL_SERVER     = $SqlServer
    AZURE_WEBAPP_NAME    = $AppName
}

Write-Step "GitHub secrets and variables for $GitHubRepo"
if (Test-GitHubCli) {
    foreach ($name in $secrets.Keys) {
        & gh secret set $name --repo $GitHubRepo --body $secrets[$name]
        if ($LASTEXITCODE -ne 0) { throw "Couldn't set the GitHub secret $name." }
    }
    foreach ($name in $variables.Keys) {
        & gh variable set $name --repo $GitHubRepo --body $variables[$name]
        if ($LASTEXITCODE -ne 0) { throw "Couldn't set the GitHub variable $name." }
    }
    & gh workflow run ci-cd.yml --repo $GitHubRepo --ref main
    Write-Host "Set. The CI/CD run has started: https://github.com/$GitHubRepo/actions"
}
else {
    Write-Host "The GitHub CLI isn't signed in here, so add these by hand:"
    Write-Host "https://github.com/$GitHubRepo/settings/secrets/actions" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Secrets tab > New repository secret:" -ForegroundColor Yellow
    foreach ($name in $secrets.Keys) { Write-Host "  $name"; Write-Host "      $($secrets[$name])" }
    Write-Host ""
    Write-Host "Variables tab > New repository variable:" -ForegroundColor Yellow
    foreach ($name in $variables.Keys) { Write-Host "  $name"; Write-Host "      $($variables[$name])" }
    Write-Host ""
    Write-Host "Then go to Actions > CI/CD > Run workflow (branch: main)."
}

# ---------------------------------------------------------------------------------------------
$HostName = Invoke-Az webapp show --resource-group $ResourceGroup --name $AppName --query defaultHostName -o tsv
Write-Step "Done"
Write-Host "Swagger (live once the deploy job finishes): https://$HostName/swagger"
Write-Host "API admin sign-in:  $AdminEmail  /  $AdminPassword"
Write-Host "SQL admin:          $SqlAdmin  /  $SqlPassword"
Write-Host "Save both passwords in your password manager, then clear this window."
