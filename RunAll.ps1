Clear-Host

# Docker Desktop may be installed for all users or only for the current user.
$dockerDesktopPaths = @(
    "$env:ProgramFiles\Docker\Docker\Docker Desktop.exe",
    "$env:LOCALAPPDATA\Programs\Docker\Docker\Docker Desktop.exe",
    "$env:USERPROFILE\AppData\Local\Programs\DockerDesktop\Docker Desktop.exe"
)

$dockerExe = $dockerDesktopPaths | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $dockerExe) {
    Write-Host "Docker Desktop executable not found in any known install location." -ForegroundColor Red
    Write-Host "Checked paths:"
    $dockerDesktopPaths | ForEach-Object { Write-Host "  - $_" }
    exit 1
}

Write-Host "Starting Docker Desktop from: $dockerExe"
Start-Process -FilePath $dockerExe

Write-Host "Waiting for Docker engine to be ready..."
while (-not (docker info 2>$null)) {
    Write-Host "." -NoNewline
    Start-Sleep -Seconds 1
}
Write-Host "`nDocker engine is ready."

Write-Host "Waiting briefly for Docker pipe to initialize..."
Start-Sleep -Seconds 3
Write-Host "Proceeding with container startup."

$backendDir = Join-Path $PSScriptRoot "backend"
$frontendDir = Join-Path $PSScriptRoot "frontend"

# Starts a Docker container and waits for its 'running' status; stops the script if it exits.
function Start-DockerContainerAndWait {
    param([string]$ContainerName)

    Write-Host "`nStarting $ContainerName..."
    docker start $ContainerName | Out-Null 

    Write-Host "Waiting for $ContainerName to be running..."
    
    $containerRunning = $false
    $containerExited = $false

    while (-not $containerRunning -and -not $containerExited) {
        Start-Sleep -Seconds 1
        $state = docker container inspect -f '{{.State.Status}}' $ContainerName 2>$null

        if ($state -eq "running") {
            $containerRunning = $true
        } elseif ($state -eq "exited") {
            $containerExited = $true
        }
        Write-Host "." -NoNewline
    }
    Write-Host "`n"

    if ($containerRunning) {
        Write-Host "$ContainerName is running."
    } elseif ($containerExited) {
        Write-Host "$ContainerName exited unexpectedly. Please check 'docker logs $ContainerName'." -ForegroundColor Red
        exit 1
    }
}

# Start containers
Start-DockerContainerAndWait -ContainerName redis
Start-DockerContainerAndWait -ContainerName kafka

Push-Location $backendDir
try {
    Write-Host "`nClean-up binaries..."
    Get-ChildItem -Path $backendDir -Include bin,obj -Recurse -Directory |
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

    Write-Host "`nClean-up logs..."
    Remove-Item -Path (Join-Path $backendDir "logs") -Recurse -Force -ErrorAction SilentlyContinue

    Write-Host "`nStarting backend..."
    # The solution filter lists the services only, so that test projects are not restored or built.
    # A new service goes both into the filter and into $services below.
    dotnet publish LetsTalk.Server.Apps.slnf -r win-x64 --self-contained false --configuration Debug
    if ($LASTEXITCODE -ne 0) {
        Write-Host "dotnet publish failed (exit code $LASTEXITCODE). Nothing was launched." -ForegroundColor Red
        exit 1
    }

    # Development: allows an empty origin list and enables Swagger; the log files get the service name.
    # The worker services (no ASP.NET) read DOTNET_ENVIRONMENT, the web ones ASPNETCORE_ENVIRONMENT.
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_ENVIRONMENT = "Development"
    $services = @(
        "API",
        "Authentication",
        "FileStorage.Service",
        "ImageProcessing.Service",
        "LinkPreview",
        "Notifications",
        "EmailService"
    )
    foreach ($service in $services) {
        $name = "LetsTalk.Server.$service"
        Start-Process -FilePath (Join-Path $backendDir "Applications\$name\bin\Debug\net10.0\win-x64\publish\$name.exe")
    }
}
finally {
    Pop-Location
}

# Own window, like the services, so that this console stays free.
Write-Host "`nStarting frontend..."
Start-Process -FilePath "powershell" -WorkingDirectory $frontendDir `
    -ArgumentList "-NoExit", "-Command", "npm install --no-save; npm run start"