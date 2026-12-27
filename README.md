# Rhythm Input

**Windows x64 instrument mapping utility · Version 1.0**

Rhythm Input provides configurable input mapping, polling preferences and virtual controller output for supported rhythm-game instruments.

## Features

- Per-model polling settings and instrument remapping.
- Support for RiffMaster, Xbox One Rock Band 4 guitars and drums, and compatible legacy instruments. PlayStation support is experimental.
- Full setup profiles with `.riprofile` import and export.
- Packaged and fallback Windows GameInput providers.
- Debug simulation, diagnostic mode and capture logs.
- Windows sign-in startup, system tray options and customizable accent colors.

## Download

Check the [Releases page](https://github.com/NRCENTER/Rhythm-Input/releases) for published builds. The V1.0 Windows x64 archive is not yet attached to a release.

## Getting started

1. Extract the entire distribution ZIP into a permanent folder.
2. Keep all bundled files together, including `gameinput.dll`.
3. Launch `Rhythm Input.exe`.
4. Follow the ViGEmBus installation prompt if required for live output.
5. Connect your supported instrument, configure mappings and enable Mappings.

## Compatibility and troubleshooting

Use the official wireless receiver for RiffMaster. Xbox One RB4 guitars and drums require an Xbox Wireless Adapter for Windows. Certain legacy and Guitar Hero Live adapters require WinUSB; use **REVERT TO XBOX DRIVER** to restore the Xbox driver after use. Double kick and the PDP Wired Legacy Adapter are unsupported.

See the [user guide](docs/USER-GUIDE.md) for detailed instructions once available. Use `Open Logs.cmd` to access logs. Settings and logs are stored in `%LOCALAPPDATA%\Rhythm Input`.

Report bugs or request features through [Issues](https://github.com/NRCENTER/Rhythm-Input/issues).

## Distribution and credits

This repository is intended for documentation and compiled Windows distributions. Application source code is not included in the supplied V1.0 package. No open-source license for Rhythm Input itself is asserted here. The distribution includes third-party license notices for RB4InstrumentMapper and ViGEm Client; retain those notices with the package.
