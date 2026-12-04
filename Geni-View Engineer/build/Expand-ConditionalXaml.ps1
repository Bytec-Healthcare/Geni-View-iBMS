param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Define
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Xml.Linq

$presentation = [System.Xml.Linq.XNamespace]"http://schemas.microsoft.com/winfx/2006/xaml/presentation"
$mc = [System.Xml.Linq.XNamespace]"http://schemas.openxmlformats.org/markup-compatibility/2006"
$keep = [System.Xml.Linq.XNamespace]("condition:" + $Define)
$dropValue = if ($Define -eq "ENGINEER") { "condition:USER" } else { "condition:ENGINEER" }
$drop = [System.Xml.Linq.XNamespace]$dropValue

$doc = [System.Xml.Linq.XDocument]::Load($Source)

$toRemove = @($doc.Descendants() | Where-Object { $_.Name.Namespace -eq $drop })
foreach ($element in $toRemove) {
    $element.Remove()
}

$toKeep = @($doc.Descendants() | Where-Object { $_.Name.Namespace -eq $keep })
foreach ($element in $toKeep) {
    $element.Name = $presentation + $element.Name.LocalName
}

$root = $doc.Root
$declarations = @($root.Attributes() | Where-Object {
        $_.IsNamespaceDeclaration -and ($_.Value -eq "condition:ENGINEER" -or $_.Value -eq "condition:USER")
    })
foreach ($declaration in $declarations) {
    $declaration.Remove()
}

$ignorable = $root.Attribute($mc + "Ignorable")
if ($null -ne $ignorable) {
    $parts = @($ignorable.Value.Split(" ", [System.StringSplitOptions]::RemoveEmptyEntries) | Where-Object { $_ -ne "engineer" -and $_ -ne "user" })
    $ignorable.Value = ($parts -join " ")
}

$processContent = $root.Attribute($mc + "ProcessContent")
if ($null -ne $processContent) {
    $processContent.Remove()
}

$destination = [System.IO.Path]::ChangeExtension($Source, ".engine.xaml")
$doc.Save($destination)
