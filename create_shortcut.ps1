$WshShell = New-Object -ComObject WScript.Shell
$DesktopPath = [Environment]::GetFolderPath('Desktop')
$Shortcut = $WshShell.CreateShortcut("$DesktopPath\Goat Drive.lnk")
$Shortcut.TargetPath = "$PSScriptRoot\GoatTray.exe"
$Shortcut.WorkingDirectory = "$PSScriptRoot"
$Shortcut.IconLocation = "$PSScriptRoot\goat.ico,0"
$Shortcut.Description = "Goat Drive Manager"
$Shortcut.Save()
Write-Host "Created Desktop Shortcut: $DesktopPath\Goat Drive.lnk"
