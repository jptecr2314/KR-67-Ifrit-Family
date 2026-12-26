# Use verified authored inputs only. Never embed user DLLs, configuration or extra files.
function Get-IfritInputs([string]$Root,[string]$Module,[string]$scratch) {
    if (!$Root) { throw 'Set -AssetRoot to the original v0.1.12 BepInEx/plugins directory. See BUILD.md.' }
    $entries = Get-Content -LiteralPath "$PSScriptRoot/ifrit-resources.sha256"
    foreach ($entry in $entries) {
        $hash, $key = $entry -split '  ',2
        if (!$key.StartsWith("$Module/")) { continue }
        $path = (Resolve-Path -LiteralPath (Join-Path $Root $key)).Path
        if ((Get-FileHash -LiteralPath $path).Hash -ne $hash) { throw "Unexpected input $key" }
        # Keep mesh records seekable. Only BC7 maps are compressed, and only
        # at build time. Avoid holding all the maps in managed memory.
        if ($key.EndsWith('.bc7')) {
            $tmp = Join-Path $scratch ($hash + '.deflate')
            if (!(Test-Path -LiteralPath $tmp)) {
                $inputFile = [IO.File]::OpenRead($path)
                try {
                    $dest = [IO.File]::Open($tmp, [IO.FileMode]::CreateNew)
                    try {
                        $dest.Write([BitConverter]::GetBytes([int]$inputFile.Length),0,4)
                        $encoder = [IO.Compression.DeflateStream]::new($dest,[IO.Compression.CompressionLevel]::Fastest,$true)
                        try { $inputFile.CopyTo($encoder) } finally { $encoder.Dispose() }
                    } finally { $dest.Dispose() }
                } finally { $inputFile.Dispose() }
            }
            $path = $tmp
            $key += '.deflate'
        }
        "/resource:$path,Ifrit/$key"
    }
}
