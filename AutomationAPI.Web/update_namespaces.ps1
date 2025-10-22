# PowerShell script to update namespaces in Web project
$files = Get-ChildItem -Path "." -Filter "*.cs" -Recurse

foreach ($file in $files) {
    $content = Get-Content $file.FullName -Raw
    $content = $content -replace "using AutomationAPI\.Application\.DTOs", "using AutomationAPI.Shared.Application.DTOs"
    $content = $content -replace "using AutomationAPI\.Application\.Interfaces", "using AutomationAPI.Shared.Application.Interfaces"
    $content = $content -replace "using AutomationAPI\.Domain\.Entities", "using AutomationAPI.Shared.Domain.Entities"
    $content = $content -replace "using AutomationAPI\.Domain\.Enums", "using AutomationAPI.Shared.Domain.Enums"
    $content = $content -replace "using AutomationAPI\.Domain\.ValueObjects", "using AutomationAPI.Shared.Domain.ValueObjects"
    $content = $content -replace "using AutomationAPI\.Models", "using AutomationAPI.Shared.Models"
    $content = $content -replace "namespace AutomationAPI\.Models", "namespace AutomationAPI.Shared.Models"
    $content = $content -replace "namespace AutomationAPI\.Application\.DTOs", "namespace AutomationAPI.Shared.Application.DTOs"
    $content = $content -replace "namespace AutomationAPI\.Application\.Interfaces", "namespace AutomationAPI.Shared.Application.Interfaces"
    $content = $content -replace "namespace AutomationAPI\.Domain\.Entities", "namespace AutomationAPI.Shared.Domain.Entities"
    $content = $content -replace "namespace AutomationAPI\.Domain\.Enums", "namespace AutomationAPI.Shared.Domain.Enums"
    $content = $content -replace "namespace AutomationAPI\.Domain\.ValueObjects", "namespace AutomationAPI.Shared.Domain.ValueObjects"
    Set-Content $file.FullName -Value $content -NoNewline
    Write-Host "Updated: $($file.FullName)"
}
