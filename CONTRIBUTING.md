# Contributing to Monitor Tray

Thanks for wanting to help out. Whether it's a bug report, an idea, or a pull
request, it's welcome here.

## Code of Conduct

Please be respectful and constructive in all interactions. We're all here to
build something useful together. The full version lives in
[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).

## Getting Started

### Prerequisites

- Windows 10 (1809) or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Two or more monitors is a big help for manual testing

### Building

```bash
dotnet build MonitorTray.slnx
```

### Running

```bash
dotnet run --project MonitorTray/MonitorTray.csproj
```

Monitor Tray runs as a tray icon, so look for it in the notification area after it
starts.

### Running Tests

```bash
dotnet test MonitorTray.slnx
```

The tests cover the logic that doesn't need a display or a desktop: saved
layout persistence, restoring a monitor's position, topology detection, and
flyout placement. The actual display changes, the tray icon, and the flyout UI
need a real machine, so give those a manual try when you touch them. If you
have two or more monitors, turn one off and back on and make sure it returns
where it was.

## How to Contribute

### Reporting Bugs

- Search [existing issues](https://github.com/baldbeardedbuilder/MonitorTray/issues)
  before opening a new one
- Include steps to reproduce, expected behavior, and actual behavior
- Tell us about your monitor setup. Display bugs are very often setup bugs.
- If Monitor Tray misbehaved, the log at `%USERPROFILE%\MonitorTray.log` is gold

### Suggesting Features

Open an issue describing the feature, why it would be useful, and any
implementation ideas you have.

### Submitting Changes

1. Fork the repository
2. Create a feature branch from `main` (`git checkout -b feature/my-change`)
3. Make your changes
4. Make sure the project builds and the tests pass
5. Commit using [conventional commits](#commit-messages)
6. Push to your fork and open a pull request against `main`

### Commit Messages

This project uses [Conventional Commits](https://www.conventionalcommits.org/).
Please format your commit messages as:

```
type: short description

Optional longer description.
```

Common types:

| Type | Description |
|------|-------------|
| `feat` | New feature |
| `fix` | Bug fix |
| `docs` | Documentation changes |
| `ci` | CI/CD changes |
| `chore` | Maintenance tasks |
| `refactor` | Code changes that don't fix a bug or add a feature |
| `test` | Adding or updating tests |

### Pull Requests

- Keep PRs focused. One logical change per PR
- Make sure CI passes (build + tests run automatically)
- Describe what changed and why
- Link any related issues (e.g., "Fixes #123")
- If you changed display behavior, say which monitor setups you tried it on

## Project Structure

```
MonitorTray/
├── MonitorTray/              # The app
│   ├── Assets/               # App icons and images
│   ├── Logic/                # Pure logic with no UI or Windows calls (unit tested)
│   ├── App.xaml(.cs)         # App startup, logging, and start with Windows
│   ├── DisplayManager.cs     # Monitor enumeration, enable/disable, saved layouts
│   ├── MainWindow.xaml(.cs)  # The flyout UI
│   ├── Native.cs             # Win32 and display configuration interop
│   ├── TrayIcon.cs           # Tray icon and its context menu
│   └── Package.appxmanifest  # Package identity and startup task
├── MonitorTray.Tests/        # Unit tests (MSTest)
└── MonitorTray.slnx
```

New logic that doesn't need to touch Windows or the UI belongs in `Logic/`, where
the test project picks it up automatically.

## License

By contributing, you agree that your contributions will be licensed under the
[MIT License](LICENSE).
