# Firma con certificado autofirmado "CN=Ing. Leonard Natividad"
param([Parameter(Mandatory)][string[]]$Dll)
$ErrorActionPreference = 'Stop'
$subj = 'CN=Ing. Leonard Natividad'
$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object Subject -eq $subj | Sort-Object NotAfter -Descending | Select-Object -First 1
if (-not $cert) {
  $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subj -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(10) -HashAlgorithm SHA256
  Write-Host "   Certificado creado: $($cert.Thumbprint)"
}
$pub = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2 (,$cert.RawData)
foreach ($s in 'Root','TrustedPublisher') {
  $st = New-Object System.Security.Cryptography.X509Certificates.X509Store($s, 'CurrentUser')
  $st.Open('ReadWrite')
  if (-not ($st.Certificates | Where-Object Thumbprint -eq $cert.Thumbprint)) { $st.Add($pub) }
  $st.Close()
}
$cer = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'Ing-Leonard-Natividad.cer'
[IO.File]::WriteAllBytes($cer, $pub.RawData)
foreach ($d in $Dll) {
  $r = Set-AuthenticodeSignature -FilePath $d -Certificate $cert -HashAlgorithm SHA256
  Write-Host "   Firma de $(Split-Path -Leaf $d): $($r.Status)"
  if ($r.Status -ne 'Valid') { throw "La firma no es valida: $($r.StatusMessage)" }
}
