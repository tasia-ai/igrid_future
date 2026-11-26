$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
& python (Join-Path $root 'package.py') @args
exit $LASTEXITCODE
