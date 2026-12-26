$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    Write-Error "csc.exe tidak ditemukan di $csc"
    exit 1
}
$src = Join-Path $PSScriptRoot "ToshibaNtfyBridge.cs"
$out = Join-Path $PSScriptRoot "ToshibaNtfyBridge.exe"
& $csc /nologo /target:winexe /optimize+ /out:$out `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    $src
if ($LASTEXITCODE -eq 0) {
    Write-Output "BUILD_OK: $out ($((Get-Item $out).Length) bytes)"
} else {
    exit $LASTEXITCODE
}
