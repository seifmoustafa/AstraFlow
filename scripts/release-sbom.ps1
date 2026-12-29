param(
    [Parameter(Mandatory)][IO.FileInfo[]]$Archives,
    [Parameter(Mandatory)][string]$Path,
    [switch]$Verify
)

$ErrorActionPreference = 'Stop'
$packages = [ordered]@{}
$relationships = [Collections.Generic.List[object]]::new()
$document = 'SPDXRef-DOCUMENT'
$files = @($Archives | Where-Object Extension -eq '.nupkg' | Sort-Object Name -Culture en-US)
if (!$files.Count) { throw 'Missing NuGet packages.' }

function New-Component([string]$Name) {
    if ($Name -notmatch '^[a-zA-Z0-9.-]+$') { throw "Unsupported SPDX component ID: $Name" }
    return [ordered]@{
        SPDXID = "SPDXRef-$Name"
        name = $Name
        downloadLocation = 'NOASSERTION'
        filesAnalyzed = $false
        licenseConcluded = 'NOASSERTION'
        licenseDeclared = 'NOASSERTION'
        copyrightText = 'NOASSERTION'
    }
}

foreach ($file in $files) {
    $archive = [IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $spec = @($archive.Entries | Where-Object Name -like '*.nuspec')
        if ($spec.Count -ne 1) { throw "Expected one manifest in $file" }
        $reader = [IO.StreamReader]::new($spec[0].Open())
        try { [xml]$xml = $reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $archive.Dispose() }
    $meta = $xml.package.metadata
    $id = [string]$meta.id
    $version = [string]$meta.version
    if ($file.Name -cne "$id.$version.nupkg" -or $packages[$id].versionInfo) {
        throw "Duplicate or mismatched package $file"
    }
    $component = New-Component $id
    $component.versionInfo = $version
    $component.packageFileName = $file.Name
    $component.checksums = @([ordered]@{ algorithm = 'SHA256'; checksumValue = (Get-FileHash $file.FullName).Hash.ToLowerInvariant() })
    if ($meta.license.type -eq 'expression') { $component.licenseDeclared = $meta.license.InnerText }
    $component.externalRefs = @([ordered]@{
        referenceCategory = 'PACKAGE-MANAGER'
        referenceType = 'purl'
        referenceLocator = "pkg:nuget/$id@$version"
    })
    $packages[$id] = $component
    $relationships.Add([ordered]@{
        spdxElementId = $document
        relationshipType = 'DESCRIBES'
        relatedSpdxElement = $component.SPDXID
    })
    # A declared NuGet floor is not a resolved consumer version.
    foreach ($dependency in $meta.SelectNodes("./*[local-name()='dependencies']//*[local-name()='dependency']")) {
        $target = $dependency.GetAttribute('id')
        if (!$packages.Contains($target)) { $packages[$target] = New-Component $target }
        $framework = $dependency.ParentNode.GetAttribute('targetFramework')
        $constraint = $dependency.GetAttribute('version')
        $relationships.Add([ordered]@{
            spdxElementId = $component.SPDXID
            relationshipType = 'DEPENDS_ON'
            relatedSpdxElement = $packages[$target].SPDXID
            comment = "NuGet targetFramework=$framework version=$constraint"
        })
    }
}

$sbom = [ordered]@{
    spdxVersion = 'SPDX-2.3'
    dataLicense = 'CC0-1.0'
    SPDXID = $document
    name = 'AstraFlow NuGet packages and declared dependencies'
    documentNamespace = "https://github.com/seifmoustafa/AstraFlow/spdx/$([guid]::NewGuid())"
    creationInfo = [ordered]@{
        creators = @('Tool: AstraFlow-release-sbom')
        created = [datetime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    }
    packages = @($packages.Values)
    relationships = $relationships.ToArray()
}
if ($Verify) {
    $actual = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
    if (!$actual.creationInfo.created -or !$actual.creationInfo.creators -or !$actual.documentNamespace) {
        throw 'Missing release SBOM metadata.'
    }
    foreach ($field in 'spdxVersion','dataLicense','SPDXID','packages','relationships') {
        if ((ConvertTo-Json -InputObject $actual[$field] -Depth 12 -Compress) -cne
            (ConvertTo-Json -InputObject $sbom[$field] -Depth 12 -Compress)) {
            throw "Release SBOM mismatch in $field."
        }
    }
} else {
    $sbom | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $Path -Encoding utf8NoBOM
}
