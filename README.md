# MYN — Personal Control Center

MYN is a Windows desktop control center built with C# and WPF. It provides a unified workspace for organizing apps, games, projects, tasks, notes, collections, files, and system activity.

## Features

- Personal workspace navigation
- App and game libraries
- Project, task, and notes management
- Collections and file organization
- Analytics and system insights
- Clipboard, downloads, startup, settings, and system views
- Global search with `Ctrl+K`
- SQLite-backed local data storage

## Requirements

- Windows 10 or later
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 or later with the **.NET desktop development** workload

## Getting Started

Clone the repository:

```powershell
git clone https://github.com/zeklat/MYN.git
cd MYN
```

Build and run from Visual Studio:

1. Open `MYN.csproj`.
2. Restore the NuGet packages.
3. Start the application with `F5`.

Or build and run from PowerShell:

```powershell
dotnet restore
 dotnet run
```

## Project Structure

- `Assets/` - Icons and images
- `Data/` - Local data and bundled app/game lists
- `Models/` - Application data models
- `Services/` - Business logic and local services
- `Themes/` - WPF application themes
- `ViewModels/` - View model classes
- `Views/` - WPF pages and views

## Data

MYN uses SQLite through `Microsoft.Data.Sqlite` for local data storage.

## License

No license has been specified for this project yet.
