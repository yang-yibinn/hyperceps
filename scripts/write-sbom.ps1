# CycloneDX build inventory of the plugin's resolved NuGet graph, including reference assemblies.
# Never copy local restore paths or package sources into the inventory.
param([Parameter(Mandatory)][string]$OutputPath)
$ErrorActionPreference = 'Stop'
$source = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\Cordyceps'
$assets = Get-Content -LiteralPath (Join-Path $source 'obj\project.assets.json') -Raw | ConvertFrom-Json
[xml]$project = Get-Content -LiteralPath (Join-Path $source 'Cordyceps.csproj') -Raw
$version = $project.SelectSingleNode('//Version').InnerText
$target = $assets.targets.'net8.0'
if (!$target) { throw 'Build the net8.0 plugin before generating its package inventory.' }

$ids = @{}
$components = foreach ($package in $target.PSObject.Properties) {
    if ($package.Value.type -ne 'package') { throw "Unexpected dependency $($package.Name)" }
    $name, $resolved = $package.Name -split '/', 2
    $id = "pkg:nuget/$name@$resolved"
    $ids[$name] = $id
    # The restore content hash can differ from the SHA-512 of the signed .nupkg file.
    $relative = $assets.libraries.($package.Name).path
    $archive = $null
    foreach ($folder in $assets.packageFolders.PSObject.Properties.Name) {
        $candidate = Join-Path (Join-Path $folder $relative) "$name.$resolved.nupkg".ToLowerInvariant()
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $archive = $candidate; break }
    }
    if (!$archive) { throw "Missing restored archive for $name" }
    $hash = (Get-FileHash -Algorithm SHA512 -LiteralPath $archive).Hash.ToLowerInvariant()
    $cacheDigest = [Convert]::FromBase64String((Get-Content -LiteralPath "$archive.sha512" -Raw))
    if ([BitConverter]::ToString($cacheDigest).Replace('-', '') -ne $hash) { throw "Digest mismatch for $name" }
    [ordered]@{
        type = 'library'
        name = $name
        version = $resolved
        'bom-ref' = $id
        purl = $id
        hashes = @(@{alg = 'SHA-512'; content = $hash})
    }
}
function Get-DependencyRefs($dependencies) {
    foreach ($property in $dependencies.PSObject.Properties) {
        if (!$ids[$property.Name]) { throw "Unresolved dependency $($property.Name)" }
        $ids[$property.Name]
    }
}
$links = foreach ($package in $target.PSObject.Properties) {
    $name = ($package.Name -split '/', 2)[0]
    [ordered]@{ ref = $ids[$name]; dependsOn = @(Get-DependencyRefs $package.Value.dependencies) }
}
$root = [ordered]@{ ref = 'hyperceps'; dependsOn = @(Get-DependencyRefs $assets.project.frameworks.'net8.0'.dependencies) }
$inventory = [ordered]@{
    bomFormat = 'CycloneDX'
    specVersion = '1.6'
    version = 1
    metadata = @{
        lifecycles = @(@{phase = 'build'})
        component = @{type = 'library'; name = 'Hyperceps'; version = $version; 'bom-ref' = 'hyperceps'}
    }
    components = @($components)
    dependencies = @($root) + @($links)
}
[IO.File]::WriteAllText($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath),
    ($inventory | ConvertTo-Json -Depth 10), (New-Object Text.UTF8Encoding $false))
