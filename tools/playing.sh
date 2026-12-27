#!/bin/bash
# Ends with 0 while somebody plays: a Godot with a window from the main checkout (HEXCOM_HOME, else E:\hexcom), and not from a worktree beside it.
powershell -NoProfile -Command "\$h = (\$env:HEXCOM_HOME, 'E:\hexcom' -ne \$null)[0]; if (Get-CimInstance Win32_Process -Filter \"Name like 'Godot%'\" | ? { \$_.CommandLine.Replace('/', '\') -match ('--path \"?' + [regex]::Escape(\$h) + '\\\\game') -and \$_.CommandLine -notmatch '--headless' }) { exit 0 } else { exit 1 }"
