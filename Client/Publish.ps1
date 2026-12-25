# Run on the release owner's Windows account only. Never package the private key.
[CmdletBinding(DefaultParameterSetName='Release')]
param(
 [Parameter(Mandatory,ParameterSetName='Init')][switch]$Init,
 [Parameter(Mandatory,ParameterSetName='Release')][string]$Exe,
 [Parameter(Mandatory,ParameterSetName='Release')][string]$Url,
 [Parameter(Mandatory,ParameterSetName='Release')][version]$Minimum,
 [Parameter(ParameterSetName='Release')][string[]]$Notes=@()
)
$ErrorActionPreference='Stop'
$dir=Join-Path $env:LOCALAPPDATA 'Revived\Publisher'
$secret=Join-Path $dir 'connect-signing.dpapi'
$public=Join-Path $PSScriptRoot 'Publisher.xml'
$rsa=[Security.Cryptography.RSA]::Create()
try {
 if($Init -and !(Test-Path -LiteralPath $secret)){
  if(Test-Path -LiteralPath $public){throw 'Public key exists. Use the original publisher Windows account.'}
  New-Item -ItemType Directory -Force -Path $dir | Out-Null
  $rsa.KeySize=3072
  $raw=$rsa.ExportPkcs8PrivateKey()
  try {
   $protected=[Security.Cryptography.ProtectedData]::Protect($raw,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
   $file=[IO.File]::Open($secret,[IO.FileMode]::CreateNew)
   try{$file.Write($protected,0,$protected.Length)}finally{$file.Dispose()}
  }finally{[Array]::Clear($raw,0,$raw.Length)}
 } else {
  $raw=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($secret),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
  try{$used=0;$rsa.ImportPkcs8PrivateKey($raw,[ref]$used)}finally{[Array]::Clear($raw,0,$raw.Length)}
 }
 $pub=$rsa.ToXmlString($false)
 if($Init -and !(Test-Path -LiteralPath $public)){[IO.File]::WriteAllText($public,$pub)}
 if($pub -cne ([IO.File]::ReadAllText($public)).Trim()){throw 'Publisher mismatch.'}
 if($Init){Write-Output 'Public key ready.';return}
 $item=Get-Item -LiteralPath $Exe
 $v=[version]$item.VersionInfo.FileVersion
 if($v -lt $Minimum){throw 'Minimum exceeds release version.'}
 $body=[IO.File]::ReadAllBytes($item.FullName)
 $sig=$rsa.SignData($body,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
 [ordered]@{
  minimum_version=$Minimum.ToString();latest_version=$v.ToString(3);download_url=$Url
  size=$body.Length;sha256=(Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
  signature=[Convert]::ToBase64String($sig);changelog=@($Notes)
 } | ConvertTo-Json
}finally{$rsa.Dispose()}
