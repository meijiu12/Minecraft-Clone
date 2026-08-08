$on = New-Object -ComObject OneNote.Application
$dir = "M:\Unity\project\Minecrafe Clone"

$ids = @(
    "{E1A39B90-21F6-4FAA-BBA4-13AA0EDE4B71}{1}{E1950487351050442144891930296423935377000151}",
    "{80C0D05E-D02B-47B9-90F8-4E40A98A2D7E}{1}{E19534103860065150506920153705156243302939081}",
    "{676DB9E5-8E9D-49C9-9320-B28EA9D2F6C8}{1}{E19528492162844824639220182627616394100151561}",
    "{46F62384-F894-4219-920C-1BB0D9CCC770}{1}{E19503750984335121914920148539355023137777991}",
    "{2DB7237C-536F-4BA6-A53B-96EBD7A6815B}{1}{E1948292167468353143251964071518171176682781}"
)

# Find all .md files except summary, sorted by name
$allMd = Get-ChildItem -LiteralPath $dir -Filter "*.md" | Where-Object { $_.Name -like "*_*" } | Sort-Object Name
$files = $allMd | Select-Object -First 5

for ($i = 0; $i -lt $files.Count; $i++) {
    $fpath = $files[$i].FullName
    Write-Host "[" -NoNewline
    Write-Host "$($files[$i].Name)" -NoNewline -ForegroundColor Cyan
    Write-Host "]" -NoNewline

    $lines = Get-Content -LiteralPath $fpath -Encoding UTF8
    $inCode = $false
    $parts = @()

    foreach ($l in $lines) {
        $s = $l -replace "]]>", "]]]]><![CDATA[>"
        if ($s.Trim() -eq "" -and -not $inCode) {
            $parts += '<one:OE><one:T><![CDATA[]]></one:T></one:OE>'
            continue
        }
        if ($s.StartsWith("```")) {
            $inCode = -not $inCode
            if (-not $inCode) { $parts += '<one:OE><one:T><![CDATA[]]></one:T></one:OE>' }
            continue
        }
        if ($inCode) {
            $parts += ('<one:OE style="font-family:Consolas;font-size:10.0pt"><one:T><![CDATA[' + $s + ']]></one:T></one:OE>')
            continue
        }
        if ($s -match '^# (.+)') {
            $parts += ('<one:OE style="font-weight:bold;font-size:20.0pt"><one:T><![CDATA[' + $matches[1] + ']]></one:T></one:OE>')
        }
        elseif ($s -match '^## (.+)') {
            $parts += ('<one:OE style="font-weight:bold;font-size:16.0pt"><one:T><![CDATA[' + $matches[1] + ']]></one:T></one:OE>')
        }
        elseif ($s -match '^### (.+)') {
            $parts += ('<one:OE style="font-weight:bold;font-size:13.0pt"><one:T><![CDATA[' + $matches[1] + ']]></one:T></one:OE>')
        }
        elseif ($s -match '^#### (.+)') {
            $parts += ('<one:OE style="font-weight:bold;font-size:11.0pt"><one:T><![CDATA[' + $matches[1] + ']]></one:T></one:OE>')
        }
        else {
            $parts += ('<one:OE><one:T><![CDATA[' + $s + ']]></one:T></one:OE>')
        }
    }

    $nl = [Environment]::NewLine
    $children = [string]::Join($nl, $parts)
    $pid = $ids[$i]

    $xml = @"
<?xml version="1.0"?>
<one:Page xmlns:one="http://schemas.microsoft.com/office/onenote/2013/onenote" ID="$pid">
  <one:PageSettings RTL="false">
    <one:PageSize><one:Automatic/></one:PageSize>
    <one:RuleLines visible="false"/>
  </one:PageSettings>
  <one:Outline>
    <one:OEChildren>
$children
    </one:OEChildren>
  </one:Outline>
</one:Page>
"@

    try {
        $ts = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
        $on.UpdatePageContent($xml, $ts)
        Write-Host " OK" -ForegroundColor Green
    }
    catch {
        Write-Host " FAIL" -ForegroundColor Red
        Write-Host "  Error: $_" -ForegroundColor Yellow
    }
}

Write-Host "Done!" -ForegroundColor Green
