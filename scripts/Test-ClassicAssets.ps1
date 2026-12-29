#requires -Version 7.6
param(
    [Parameter(Mandatory)][string]$Project,
    [string]$Library = "$PSScriptRoot/../../ked-launcher/lib/R03/St.Authoring.dll",
    [string]$ExpectedFingerprint,
    [switch]$Compose
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Project).Path
$dll = "$PSScriptRoot/../../ked-presentation-runtime/Assets/Ked.Presentation/Core/Ked.AssetKeys.dll"
if ((Get-FileHash $dll).Hash -cne 'DDDF8B7461A3942EADA58F76D7F54BA0BA4B3AD30D648BF899905B12FFE33D38') {
    throw 'R03 Ked.AssetKeys.dll SHA-256 mismatch'
}
Add-Type -Path $dll
$dir = Split-Path -Parent (Resolve-Path -LiteralPath $Library).Path
if ((Get-FileHash "$dir/Ked.AssetKeys.dll").Hash -cne (Get-FileHash $dll).Hash) { throw "Wrong authoring key library" }
foreach ($name in "Ked.Presentation.Core","St.Spec") { [void][Reflection.Assembly]::LoadFrom("$dir/$name.dll") }
[void][Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Library).Path)
$specs = [Ked.Presentation.Core.StageCommandSpecTable]::Default
if ($Compose) {
    $stage = "$root/story/staging"
    $settings = [St.Authoring.Composing.ComposeSettings]::Load($stage)
    $outcome = [St.Authoring.Composing.ComposeFolder]::Run($stage, $settings, $false, $specs)
    if (!$outcome.Result.Ok -or $outcome.Held) { throw "Composition blocked $($outcome.Result.Errors) $($outcome.Files)" }
}
function Read-Document([string]$name) {
    Get-Content -LiteralPath "$root/$name" -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
}
$kinds = @{
    backgrounds='Background'; 'cutin-panels'='CutInPanel'; popups='Popup'
    emojis='EmojiImage'; audio='Audio'; portraits='Portrait'
}
$entries = [Collections.Generic.List[ValueTuple[Ked.AssetKeys.AssetKind,string]]]::new()
foreach ($file in Get-ChildItem -LiteralPath "$root/assets" -File -Recurse) {
    $path = [IO.Path]::GetRelativePath($root, $file.FullName).Replace('\','/')
    $folder = $path.Split('/')[1]
    if ($folder -cnotin $kinds.Keys) { continue } # title 및 music은 UI 전용이다.
    $kind = [Ked.AssetKeys.AssetKind]$kinds[$folder]
    $extension = if ($kind -eq 'Audio') { '.wav' } else { '.png' }
    if ($file.Extension -ieq $extension) { $entries.Add([ValueTuple]::Create($kind,$path)) }
}
$index = [Ked.AssetKeys.AssetIndex]::new($entries)
function Resolve-Key([string]$kind, [string]$value, [string]$source) {
    if ($kind -cnotin $kinds.Values) { throw "$source unknown kind $kind" }
    $key = [Ked.AssetKeys.AssetKey]::Parse($kind,$value)
    $path = $index.Resolve($key)
    if (!$path) { throw "$source missing $kind $value" }
    return $key
}

$spec = Read-Document 'game/template-assets.json'
if ($spec.format -cne 'ked-template-assets/1' -or $spec.templateId -cne 'ked-template-classic' -or
    $spec.assets -isnot [array]) { throw 'Invalid game/template-assets.json' }
$declared = [Collections.Generic.HashSet[Ked.AssetKeys.AssetKey]]::new()
foreach ($row in $spec.assets) {
    $key = Resolve-Key $row.kind $row.key 'game/template-assets.json'
    if ($key.Value -cne $row.key -or !$declared.Add($key)) { throw "Duplicate or noncanonical key $($row.key)" }
}
function Require-Declared($kind, $value, $source) {
    $key = Resolve-Key $kind $value $source
    if (!$declared.Contains($key)) { throw "$source undeclared $kind $value" }
}
foreach ($key in @('cover','booth','booth_listen','bazaar_street_day')) {
    if ($index.Resolve([Ked.AssetKeys.AssetKey]::Parse('Background',$key))) {
        Require-Declared Background $key Classic
    }
}
foreach ($key in @('title','shore','reply')) {
    if ($index.Resolve([Ked.AssetKeys.AssetKey]::Parse('Audio',$key))) {
        Require-Declared Audio $key Classic
    }
}
if (Test-Path "$root/game/ending.json") {
    $ending = Read-Document 'game/ending.json'
    if ($ending.music) { Require-Declared Audio $ending.music ending }
    if ($ending.picture) { Require-Declared Background $ending.picture ending }
}
if (Test-Path "$root/game/archive.json") {
    $archive = Read-Document 'game/archive.json'
    foreach ($key in $archive.album.Keys) { Require-Declared Background $key album }
    foreach ($item in @($archive.scenes.Values) + @($archive.notes) + @($archive.epilogues)) {
        if ($item.picture) { Require-Declared Background $item.picture archive }
    }
}
$frames = 0
if (Test-Path "$root/game/emojis.json") {
    $sheet = Read-Document 'game/emojis.json'
    if ($sheet.schema -cne 'emojis/2' -or $sheet.emojis -isnot [array]) { throw 'Invalid game/emojis.json' }
    foreach ($emoji in $sheet.emojis) {
        foreach ($rig in $emoji.rigs) { $null = Resolve-Key EmojiImage $rig.sprite $emoji.name }
        foreach ($clip in $emoji.clips) {
            foreach ($track in $clip.tracks) {
                if ($track.channel -cne 'sprite') { continue }
                foreach ($frame in $track.keys) {
                    $null = Resolve-Key EmojiImage $frame.s "$($emoji.name)/$($clip.name) F$($frame.f)"
                    $frames++
                }
            }
        }
    }
}
$info = Read-Document "ked-project.json"
$report = [St.Authoring.Reading.ScriptAssets]::Read($root, $specs)
if ($info.template.id -cne $spec.templateId -or $report.ProjectId -cne $info.projectId -or
    ![string]::Equals($report.Project, $root, [StringComparison]::OrdinalIgnoreCase) -or $report.Problems.Count) {
    throw "Invalid script references or project identity $root"
}
if ($ExpectedFingerprint -and $report.Fingerprint -cne $ExpectedFingerprint) { throw "Stale script fingerprint" }
$book = Read-Document 'game/script/index.json'
$yarn = @(Get-ChildItem "$root/game/script" -File -Filter '*.yarn')
$paths = [string[]](@('index.json') + $book.chapters + @($yarn.Name))
[array]::Sort($paths,[StringComparer]::Ordinal)
$rows = foreach ($name in $paths) {
    if ([IO.Path]::GetFileName($name) -cne $name) { throw "Invalid file $name" }
    $path = "game/script/$name"
    $hash = (Get-FileHash -LiteralPath "$root/$path").Hash.ToLowerInvariant()
    "$path`t$hash`n"
}
$digest = [Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes(($rows -join '')))
if ($report.fingerprint -cne [Convert]::ToHexString($digest).ToLowerInvariant() -or $report.scripts -ne $yarn.Count) {
    throw 'Stale script fingerprint'
}

$resolved = foreach ($use in $report.Uses) {
    if ($null -ne $use.Resolved) {
        $null = Resolve-Key $use.Resolved.Kind $use.Resolved.Value "$($use.File) $($use.Line) $($use.Command)"
        ,@($use.Resolved.Kind.ToString(), $use.Resolved.Value)
    }
}
@{ fingerprint = $report.Fingerprint; resolved = @($resolved) } | ConvertTo-Json -Depth 4 -Compress
