$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
& python (Join-Path $root 'plugin_tool.py') install @args
exit $LASTEXITCODE
