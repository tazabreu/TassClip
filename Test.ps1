# Runs on Windows PowerShell 5.1 and PowerShell 7. Keep this file ASCII.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$exe="$PSScriptRoot\TassClip.exe"
$check=Start-Process $exe --smoke -PassThru -WindowStyle Hidden
$null=$check.Handle
$p=Start-Process $exe --test -PassThru -WindowStyle Hidden
$handler=New-Object Net.Http.HttpClientHandler
$handler.UseProxy=$false
$client=New-Object Net.Http.HttpClient($handler)
$client.Timeout=[TimeSpan]::FromSeconds(10)
$utf=New-Object Text.UTF8Encoding($false)

function Send-Request($method,$path,$expected,$token='fixture',[byte[]]$body=$null,$name=$null){
  $request=New-Object Net.Http.HttpRequestMessage((New-Object Net.Http.HttpMethod($method)),"http://127.0.0.1:49362$path")
  if($token){[void]$request.Headers.TryAddWithoutValidation('Authorization',"Bearer $token")}
  if($name){[void]$request.Headers.TryAddWithoutValidation('X-Name',$name)}
  if($method -eq 'POST'){
    if($null -eq $body){$body=New-Object byte[] 0}
    $request.Content=New-Object Net.Http.ByteArrayContent(,$body)
  }
  $response=$client.SendAsync($request).GetAwaiter().GetResult()
  if([int]$response.StatusCode -ne $expected){throw "$method $path expected $expected, got $([int]$response.StatusCode)"}
  Write-Host "$method $path $expected OK"
  return ,$response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
}
function Read-Text($bytes){$utf.GetString($bytes)}

try {
  for($i=0;$i -lt 50;$i++){
    if($p.HasExited){throw 'Startup failed'}
    $socket=New-Object Net.Sockets.TcpClient
    try{$socket.Connect('127.0.0.1',49362);break}catch{Start-Sleep -Milliseconds 100}finally{$socket.Close()}
  }
  $sample='S'+[char]0xE3+'o Paulo '+[char]::ConvertFromUtf32(0x1F3C3)+"`nhttps://example.com/?a=1&b=2"
  [void](Send-Request GET /clip 401 $null)
  [void](Send-Request GET /inbox 401 $null)
  [void](Send-Request POST /clip 200 fixture $utf.GetBytes($sample))
  if((Read-Text (Send-Request GET /clip 200)) -cne $sample){throw 'Text mismatch'}
  [void](Send-Request POST /clip 413 fixture (New-Object byte[] 65537))
  [void](Send-Request POST /clip 400 fixture ([byte[]](65,0)))
  if((Read-Text (Send-Request GET / 200 $null)) -notmatch 'TassClip'){throw 'Web'}
  $manifest=Read-Text (Send-Request GET /manifest.json 200 $null) | ConvertFrom-Json
  if($manifest.name -ne 'TassClip'){throw 'Manifest'}
  $iconBytes=Send-Request GET /icon.png 200 $null
  if($iconBytes.Length -lt 100 -or $iconBytes[0] -ne 0x89 -or $iconBytes[1] -ne 0x50){throw 'Icon'}
  if((Read-Text (Send-Request POST /pair 200 pair-test)) -ne 'fixture'){throw 'Pair'}
  [void](Send-Request POST /pair 401 pair-test)
  if((Read-Text (Send-Request GET /inbox 200)) -ne '{}'){throw 'Inbox should be empty'}
  $bytes=[IO.File]::ReadAllBytes("$PSScriptRoot\TassClip.png")
  [void](Send-Request POST /file 200 fixture $bytes 'foto%22%5C.png')
  $item=Read-Text (Send-Request GET /inbox 200) | ConvertFrom-Json
  if($item.kind -ne 'file' -or $item.name -ne 'foto__.png' -or $item.size -ne $bytes.Length -or $item.count -ne 1){throw 'Inbox'}
  $reply=Send-Request GET /file 200
  if([Convert]::ToBase64String($bytes) -cne [Convert]::ToBase64String($reply)){throw 'File mismatch'}
  [void](Send-Request GET /file 404)
  if(!$check.WaitForExit(30000)){throw 'Window test timed out'}
  if($check.ExitCode -ne 0){throw 'Window test failed, see smoke.log'}
  Write-Host 'Windows and Tailscale states OK'
} finally {
  $client.Dispose()
  foreach($process in $p,$check){if(!$process.HasExited){$process.Kill()}}
}
