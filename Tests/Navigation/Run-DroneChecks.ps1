param([string]$UnityData = 'C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Data')
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$outputFolder = Join-Path $projectRoot 'Temp/DroneChecks'
New-Item -ItemType Directory -Path $outputFolder -Force | Out-Null
$sdk = Get-ChildItem -LiteralPath "$UnityData/DotNetSdk/sdk" -Directory | Sort-Object Name -Descending | Select-Object -First 1
$referencePack = Get-ChildItem -LiteralPath "$UnityData/DotNetSdk/packs/Microsoft.NETCore.App.Ref" -Directory | Sort-Object Name -Descending | Select-Object -First 1
$arguments = @('-nologo', '-target:exe', '-nostdlib+', "-out:$outputFolder/DroneChecks.dll")
$arguments += Get-ChildItem "$($referencePack.FullName)/ref/net8.0/*.dll" | ForEach-Object { '-reference:' + $_.FullName }
$arguments += "-reference:$UnityData/Managed/UnityEngine/UnityEngine.CoreModule.dll"
$arguments += "$projectRoot/Assets/_Project/Scripts/Shared/AStarPathfinder.cs",
    "$projectRoot/Assets/_Project/Scripts/Core/Contracts.cs", "$projectRoot/Assets/_Project/Scripts/Core/IGridView.cs",
    "$projectRoot/Assets/_Project/Scripts/Agents/Drone/DroneBrain.cs", "$PSScriptRoot/DroneBrainChecks.cs"
& "$UnityData/DotNetSdk/dotnet.exe" "$($sdk.FullName)/Roslyn/bincore/csc.dll" @arguments
if ($LASTEXITCODE -ne 0) { throw 'Drone checks did not compile.' }
Copy-Item "$UnityData/Managed/UnityEngine/UnityEngine.CoreModule.dll" $outputFolder -Force
$sharedInternals = "$UnityData/Managed/UnityEngine/UnityEngine.SharedInternalsModule.dll"
if (Test-Path -LiteralPath $sharedInternals) { Copy-Item $sharedInternals $outputFolder -Force }
'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' | Set-Content "$outputFolder/DroneChecks.runtimeconfig.json"
& "$UnityData/DotNetSdk/dotnet.exe" "$outputFolder/DroneChecks.dll"
if ($LASTEXITCODE -ne 0) { throw 'Drone checks failed.' }
