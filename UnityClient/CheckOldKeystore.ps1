# user.keystore 비밀번호 확인기 - 맞으면 user_keystore_password.txt (git 제외) 에 저장한다. 입력은 화면에 보이지 않는다.
$ErrorActionPreference = 'Continue'
$here = $PSScriptRoot
$keystore = Join-Path $here 'user.keystore'
$out = Join-Path $here 'user_keystore_password.txt'
$keytool = Get-ChildItem 'C:\Program Files\Unity\Hub\Editor\*\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe' | Select-Object -First 1 -ExpandProperty FullName
if (-not $keytool) { Write-Host 'keytool 을 찾지 못했습니다 (Unity Android 모듈 필요)'; exit 1 }

function Read-Secret($prompt) {
    $s = Read-Host $prompt -AsSecureString
    [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($s))
}

function Test-KeyPass($store, $key) {
    $tmp = [IO.Path]::GetTempFileName()
    & $keytool -certreq -alias user -keystore $keystore -storepass $store -keypass $key -file $tmp 2>&1 | Out-Null
    $ok = $LASTEXITCODE -eq 0
    Remove-Item $tmp -ErrorAction SilentlyContinue
    return $ok
}

Write-Host '예전 키스토어(user.keystore, alias user) 비밀번호를 찾습니다. 빈 줄을 입력하면 끝납니다.'
while ($true) {
    $p = Read-Secret '비밀번호'
    if ([string]::IsNullOrEmpty($p)) { break }
    & $keytool -list -keystore $keystore -storepass $p 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host '  틀림'; continue }
    Write-Host '  키스토어 비밀번호 맞음!'
    $k = $p
    if (-not (Test-KeyPass $p $k)) {
        Write-Host '  키(alias user) 비밀번호는 다릅니다. 키 비밀번호를 입력하세요.'
        while ($true) {
            $k = Read-Secret '키 비밀번호'
            if ([string]::IsNullOrEmpty($k)) { exit 1 }
            if (Test-KeyPass $p $k) { break }
            Write-Host '  틀림'
        }
    }
    $text = "# user.keystore (alias user). 1줄=키스토어 비밀번호, 2줄=키 비밀번호. git 제외 - 따로 백업할 것`n$p`n$k`n"
    [IO.File]::WriteAllText($out, $text, (New-Object Text.UTF8Encoding $false))
    Write-Host "  저장: $out"
    exit 0
}
exit 1
