# Kagi for Flow Launcher

Ask Kagi a question or translate text directly in [Flow Launcher](https://www.flowlauncher.com/). Both plugins use your existing [kagi-cli](https://github.com/Microck/kagi-cli) setup.

| Type this in Flow | What happens when you press Enter |
| --- | --- |
| `kq why is the sky blue` | Opens a wide, scrollable Markdown preview when the answer arrives. |
| `kt buenos días` | Detects the source language and translates into English. |
| `kt es: good morning` | Translates into Spanish. Replace `es` with another language code. |

Press **Enter** again to copy the translation or original Markdown. **F1** toggles the answer preview.

## Install on Windows

1. Install and configure [kagi-cli](https://github.com/Microck/kagi-cli). Check that `kagi.exe quick "why is the sky blue"` and `kagi.exe translate "hola"` work in PowerShell.
2. Make sure Flow Launcher can find `kagi.exe` on your PATH. Start Flow Launcher and leave it running.
3. Download and extract [the source ZIP](https://github.com/Microck/flow-launcher-kagi/archive/refs/heads/main.zip). Open PowerShell 7.5 in the extracted folder and run `./install.ps1`.
4. Restart Flow Launcher to load both plugins.

The installer compiles against the running copy of Flow and installs into `%APPDATA%\FlowLauncher\Plugins`. Tested with Flow Launcher 2.1.4 and PowerShell 7.5.4. Automatic preview uses Flow's main view model, which may change between versions.

Queries go to Kagi through the CLI when you submit them. The plugins use the CLI's existing authentication. Submitted text is passed as a command-line argument.

This is an unofficial integration. The icons come from [Kagi Search](https://kagi.com/favicon-32x32.png) and [Kagi Translate](https://translate.kagi.com/icons/favicon-96x96.png).
