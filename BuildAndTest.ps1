param([switch]$BuildOnly)
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$csc='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src=@("WiFiRadar.cs","Dashboard.cs","RoomMap.cs","NativeMonitor.cs","Quality.cs","Finder.cs","WifiApi.cs","Doctor.cs","History.cs","Insights.cs","Traffic.cs","Widget.cs","WidgetPanel.cs","Theme.cs","Walk.cs","Pixels.cs","Details.cs")
$src+="Locator.cs"
$src+="Cockpit.cs"
& $csc /nologo /win32manifest:Radar.manifest /target:winexe /optimize+ /win32icon:Radar.ico /out:WiFiRadar.exe $src
if($LASTEXITCODE -ne 0){throw "Build failed"}
if($BuildOnly){return}
& $csc /nologo /win32manifest:Radar.manifest /out:WalkTest.exe /main:WalkTest $src WalkTest.cs
if($LASTEXITCODE -eq 0){ .\WalkTest.exe }
if($LASTEXITCODE -ne 0){throw 'Walk tests failed'}
& $csc /nologo /win32manifest:Radar.manifest /out:WidgetTest.exe /win32icon:Radar.ico /main:WidgetTest $src WidgetTest.cs
if($LASTEXITCODE -eq 0){ .\WidgetTest.exe }
if($LASTEXITCODE -ne 0){throw 'Widget tests failed'}
& $csc /nologo /win32manifest:Radar.manifest /out:DisplayTest.exe /main:DisplayTest $src DisplayTest.cs
if($LASTEXITCODE -eq 0){ .\DisplayTest.exe }
if($LASTEXITCODE -ne 0){throw 'display tests failed'}
& $csc /nologo /win32manifest:Radar.manifest /out:UpgradeTest.exe /main:UpgradeTest $src UpgradeTest.cs
if($LASTEXITCODE -eq 0){ .\UpgradeTest.exe }
if($LASTEXITCODE -ne 0){throw 'upgrade tests failed'}
& $csc /nologo /win32manifest:Radar.manifest /out:FinderTest.exe /main:FinderTest $src FinderTest.cs
if($LASTEXITCODE -eq 0){ .\FinderTest.exe }
if($LASTEXITCODE -ne 0){throw "Finder check failed"}
