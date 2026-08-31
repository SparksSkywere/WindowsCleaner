# Windows Cleaner

Windows cleanup and optimization utility — junk, browsers, registry, and system tools.

## Requirements

- Windows 10/11
- For building: [.NET 8 SDK](https://dotnet.microsoft.com/download)

## Install (release packages)

Build installers:

```powershell
powershell -ExecutionPolicy Bypass -File .\build-installer.ps1
```

The installer creates **Start Menu** and **Desktop** shortcuts under Skywere Industries (both on by default; you can uncheck them).

### GUI

1. Launch **Windows Cleaner**
2. Run **Health Check** or **Custom Clean**
3. Use **Registry** and **Tools** for startup, uninstall, restore points, disk analyzer, and related tasks
4. **Options** for theme, exclusions, and daily schedule

### CLI

```text
WindowsCleaner.exe --analyze --no-ui
WindowsCleaner.exe --clean --no-ui
WindowsCleaner.exe --schedule-create --at 10:00
WindowsCleaner.exe --schedule-remove
WindowsCleaner.exe --help
```

## License
This repository is licensed under the MIT License as provided in the LICENSE file included with the project.
