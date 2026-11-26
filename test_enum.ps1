$proc = Start-Process -FilePath ".\GoatDaemon.exe" -PassThru
Start-Sleep -Seconds 2
try {
    Write-Host "Testing enumeration..."
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $items = [System.IO.Directory]::GetFileSystemEntries("C:\Users\mohit\Goat Drive")
    $sw.Stop()
    Write-Host "Enumerated $($items.Count) items in $($sw.ElapsedMilliseconds) ms"

    $firstDir = [System.IO.Directory]::GetDirectories("C:\Users\mohit\Goat Drive") | Select-Object -First 1
    Write-Host "Testing subfolder: $firstDir"
    $sw.Restart()
    $subItems = [System.IO.Directory]::GetFileSystemEntries($firstDir)
    $sw.Stop()
    Write-Host "Enumerated subfolder $($subItems.Count) items in $($sw.ElapsedMilliseconds) ms"
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
} finally {
    Stop-Process -Id $proc.Id -Force
}
