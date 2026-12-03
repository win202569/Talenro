# Test-fixture reference encoder. Reads only the committed synthetic manifest;
# never writes pins, invokes production code, or discovers live files/processes.
$fixture=Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Talenro.Demo.Tests/Fixtures/guardian-manifest-v1.json') -Raw | ConvertFrom-Json -AsHashtable
$bytes=[Collections.Generic.List[byte]]::new()
function TextBytes([string]$value){$b=[Text.UTF8Encoding]::new($false,$true).GetBytes($value);$bytes.AddRange([BitConverter]::GetBytes([uint32]$b.Length));$bytes.AddRange($b)}
foreach($name in $fixture.Keys){
    TextBytes $name
    $value=$fixture[$name]
    if($value -is [string]){$bytes.Add(1);TextBytes $value}
    elseif($value -is [System.Collections.IDictionary]){
        $bytes.Add(3);$bytes.AddRange([BitConverter]::GetBytes([uint32]$value.Count))
        $keys=[string[]]@($value.Keys);[Array]::Sort($keys,[StringComparer]::Ordinal)
        foreach($key in $keys){TextBytes $key;TextBytes $value[$key]}
    }else{$bytes.Add(2);$bytes.AddRange([BitConverter]::GetBytes([long]$value))}
}
[pscustomobject]@{Hex=[Convert]::ToHexString($bytes.ToArray()).ToLowerInvariant();Digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes.ToArray())).ToLowerInvariant() } | ConvertTo-Json -Compress
