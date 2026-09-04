# Test SSH Upload and Download
# This script tests the SSH upload and download functionality

$apiUrl = "http://localhost:7000"

# SSH Connection Details (update these with your SSH server details)
$sshHost = "localhost"  # Change to your SSH server
$sshPort = 22
$sshUser = "testuser"    # Change to your SSH username
$sshPassword = "testpass"  # Change to your SSH password or use privateKeyPath
$sshPrivateKeyPath = $null  # Or provide path to private key: "C:\path\to\key"

# Test file paths
$localTestFile = "test_upload.txt"
$remoteTestFile = "/tmp/test_upload_$(Get-Date -Format 'yyyyMMddHHmmss').txt"
$localDownloadFile = "test_download.txt"

Write-Host "=== SSH Upload and Download Test ===" -ForegroundColor Cyan
Write-Host ""

# Check if test file exists
if (-not (Test-Path $localTestFile)) {
    Write-Host "Error: Test file '$localTestFile' not found!" -ForegroundColor Red
    exit 1
}

$fileSize = (Get-Item $localTestFile).Length
Write-Host "Test file: $localTestFile ($fileSize bytes)" -ForegroundColor Green
Write-Host ""

# ===== TEST UPLOAD =====
Write-Host "=== Testing SSH Upload ===" -ForegroundColor Yellow

$uploadId = "test-upload-$(Get-Date -Format 'yyyyMMddHHmmss')"

$uploadFormData = @{
    UploadId = $uploadId
    Host = $sshHost
    Port = $sshPort
    User = $sshUser
    RemotePath = $remoteTestFile
    LocalPath = (Resolve-Path $localTestFile).Path
    UseManaged = "true"
    StrictHostKeyChecking = "false"
    WaitSeconds = "0"
}

if ($sshPassword) {
    $uploadFormData["Password"] = $sshPassword
}
if ($sshPrivateKeyPath) {
    $uploadFormData["PrivateKeyPath"] = $sshPrivateKeyPath
}

try {
    Write-Host "Starting upload..." -ForegroundColor Cyan
    $uploadResponse = Invoke-RestMethod -Uri "$apiUrl/api/ssh/upload/start" -Method Post -Form $uploadFormData
    
    if ($uploadResponse.success) {
        Write-Host "Upload started successfully!" -ForegroundColor Green
        Write-Host "Upload ID: $uploadId" -ForegroundColor Gray
        
        # Wait for upload to complete
        Write-Host "Waiting for upload to complete..." -ForegroundColor Cyan
        $maxWait = 60
        $waited = 0
        while ($waited -lt $maxWait) {
            Start-Sleep -Seconds 1
            $progressResponse = Invoke-RestMethod -Uri "$apiUrl/api/ssh/upload/progress/$uploadId" -Method Get
            $waited++
            
            if ($progressResponse.progress) {
                $status = $progressResponse.progress.status
                $uploaded = $progressResponse.progress.uploadedBytes
                $total = $progressResponse.progress.totalBytes
                $percent = if ($total -gt 0) { [math]::Round(($uploaded / $total) * 100, 2) } else { 0 }
                
                Write-Host "  Status: $status | Progress: $percent% ($uploaded / $total bytes)" -ForegroundColor Gray
                
                if ($status -eq "Completed") {
                    Write-Host "Upload completed successfully!" -ForegroundColor Green
                    break
                }
                if ($status -eq "Failed") {
                    Write-Host "Upload failed: $($progressResponse.progress.error)" -ForegroundColor Red
                    exit 1
                }
            }
        }
        
        if ($waited -ge $maxWait) {
            Write-Host "Upload timeout!" -ForegroundColor Red
            exit 1
        }
    } else {
        Write-Host "Upload failed to start: $($uploadResponse.error)" -ForegroundColor Red
        exit 1
    }
} catch {
    Write-Host "Error during upload: $_" -ForegroundColor Red
    exit 1
}

Write-Host ""

# ===== TEST DOWNLOAD =====
Write-Host "=== Testing SSH Download ===" -ForegroundColor Yellow

$downloadId = "test-download-$(Get-Date -Format 'yyyyMMddHHmmss')"

$downloadFormData = @{
    DownloadId = $downloadId
    Host = $sshHost
    Port = $sshPort
    User = $sshUser
    RemotePath = $remoteTestFile
    LocalPath = (Resolve-Path ".").Path + "\$localDownloadFile"
    UseManaged = "true"
    StrictHostKeyChecking = "false"
    WaitSeconds = "0"
}

if ($sshPassword) {
    $downloadFormData["Password"] = $sshPassword
}
if ($sshPrivateKeyPath) {
    $downloadFormData["PrivateKeyPath"] = $sshPrivateKeyPath
}

try {
    Write-Host "Starting download..." -ForegroundColor Cyan
    $downloadResponse = Invoke-RestMethod -Uri "$apiUrl/api/ssh/download/start" -Method Post -Form $downloadFormData
    
    if ($downloadResponse.success) {
        Write-Host "Download started successfully!" -ForegroundColor Green
        Write-Host "Download ID: $downloadId" -ForegroundColor Gray
        
        # Wait for download to complete
        Write-Host "Waiting for download to complete..." -ForegroundColor Cyan
        $maxWait = 60
        $waited = 0
        while ($waited -lt $maxWait) {
            Start-Sleep -Seconds 1
            $progressResponse = Invoke-RestMethod -Uri "$apiUrl/api/ssh/download/progress/$downloadId" -Method Get
            $waited++
            
            if ($progressResponse.progress) {
                $status = $progressResponse.progress.status
                $downloaded = $progressResponse.progress.downloadedBytes
                $total = $progressResponse.progress.totalBytes
                $percent = if ($total -gt 0) { [math]::Round(($downloaded / $total) * 100, 2) } else { 0 }
                
                Write-Host "  Status: $status | Progress: $percent% ($downloaded / $total bytes)" -ForegroundColor Gray
                
                if ($status -eq "Completed") {
                    Write-Host "Download completed successfully!" -ForegroundColor Green
                    break
                }
                if ($status -eq "Failed") {
                    Write-Host "Download failed: $($progressResponse.progress.error)" -ForegroundColor Red
                    exit 1
                }
            }
        }
        
        if ($waited -ge $maxWait) {
            Write-Host "Download timeout!" -ForegroundColor Red
            exit 1
        }
    } else {
        Write-Host "Download failed to start: $($downloadResponse.error)" -ForegroundColor Red
        exit 1
    }
} catch {
    Write-Host "Error during download: $_" -ForegroundColor Red
    exit 1
}

Write-Host ""

# ===== VERIFY FILES =====
Write-Host "=== Verifying Files ===" -ForegroundColor Yellow

if (Test-Path $localDownloadFile) {
    $originalContent = Get-Content $localTestFile -Raw
    $downloadedContent = Get-Content $localDownloadFile -Raw
    
    if ($originalContent -eq $downloadedContent) {
        Write-Host "SUCCESS: Files match! Upload and download work correctly." -ForegroundColor Green
        Write-Host "Original file size: $((Get-Item $localTestFile).Length) bytes" -ForegroundColor Gray
        Write-Host "Downloaded file size: $((Get-Item $localDownloadFile).Length) bytes" -ForegroundColor Gray
    } else {
        Write-Host "ERROR: Files do not match!" -ForegroundColor Red
        Write-Host "Original length: $($originalContent.Length)" -ForegroundColor Gray
        Write-Host "Downloaded length: $($downloadedContent.Length)" -ForegroundColor Gray
        exit 1
    }
} else {
    Write-Host "ERROR: Downloaded file not found!" -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "=== Test Complete ===" -ForegroundColor Cyan




