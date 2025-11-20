# GhostLogOff

GhostLogOff is a small, self-contained Windows console tool that finds and logs off **disconnected (RDP/Terminal Services) user sessions** on a server.

It wraps the built-in `query user` and `logoff` commands with safer parsing, filtering, confirmation prompts, and optional logging to a file.

> Target scenario: you have Windows servers where users leave RDP sessions hanging around in a `Disc` / `Disconnected` state, and you want a quick way to list and clean them up.

---

## Features

- Lists **disconnected user sessions** (`Disc` / `Disconnected`) on a given Windows server
- Can **log off** all disconnected sessions or only selected users
- Supports a **preview (what-if)** mode with no changes
- Optional **per-session confirmation** prompt
- Optional **logging to a file** (append mode, with timestamps)
- Native AOT, **single-file, self-contained** Windows x64 binary (no .NET runtime required)
- Can be configured to **require Administrator** via app manifest and runtime check

---

## Requirements

- Windows x64
- Administrator rights (required to query and log off sessions on the target server)
- When running from source:
  - [.NET 9 SDK](https://dotnet.microsoft.com/) (or higher compatible with `net9.0`)

The published EXE (self-contained, AOT) does **not** require .NET to be installed on the target machine.

---

## Command-line usage

Basic syntax:

```text
GhostLogOff [options]
```

### Options

| Option              | Description                                                                                  |
|---------------------|----------------------------------------------------------------------------------------------|
| `--server <name>`   | Target server name. Default is the local machine.                                            |
| `--user <user>`     | Filter by username. Can be specified multiple times.                                         |
| `--confirm`         | Ask for confirmation before logging off each session.                                        |
| `--whatif`          | Preview actions only; do **not** actually log off sessions.                                  |
| `--list`            | Only list disconnected sessions; do not log off anything.                                    |
| `--logfile <path>`  | Append log output (with timestamps) to the specified log file.                               |
| `--logfile=<path>`  | Same as above, alternative syntax.                                                           |
| `--help`, `-h`      | Show usage/help text.                                                                        |

---

## Examples

### 1. List disconnected sessions (local server)

```powershell
GhostLogOff --list
```

### 2. Preview what would be logged off (no changes)

```powershell
GhostLogOff --whatif
```

### 3. Log off all disconnected sessions on local server

```powershell
GhostLogOff
```

### 4. Log off only specific user(s)

```powershell
GhostLogOff --user jsmith --user adoE
```

### 5. Ask for confirmation before logging off each session

```powershell
GhostLogOff --confirm
```

### 6. Remote server with logging

```powershell
GhostLogOff --server MY-WIN-SRV01 --logfile C:\Logs\GhostLogOff-MY-WIN-SRV01.log
```

---

## Logging

When you supply `--logfile`, GhostLogOff will:

- Create the log file (and directories) if needed
- Append log lines with timestamps
- Mirror log output to both **console** and **log file**

Example log line format:

```text
2025-11-20 12:34:56 Logging off: SessionId=5, User=jsmith, SessionName=rdp-tcp#4, State=Disc
```

This makes it easy to track what was cleaned up and when.

---

## Elevation / Administrator requirements

GhostLogOff needs to run with Administrator rights to:

- Query RDP/Terminal Services sessions (`query user`)
- Log off sessions (`logoff <id>`)

The project is set up to:

1. Include an **application manifest** that requests `requireAdministrator`, so running the EXE will trigger a UAC prompt.
2. Perform a **runtime check** using `WindowsIdentity` / `WindowsPrincipal` and exit with a clear message if not elevated.

If you run it via `dotnet run` from source, make sure your shell is running **as Administrator**.

---

## Building from source

### Clone the repo

```bash
git clone https://github.com/your-org-or-user/GhostLogOff.git
cd GhostLogOff
```

### Build (framework-dependent, from source)

```bash
dotnet build -c Release
```

### Publish as a single-file, self-contained, Native AOT Win-x64 EXE

The project file is already configured for:

- `net9.0`
- `PublishAot=true`
- `SelfContained=true`
- `PublishSingleFile=true`
- `RuntimeIdentifier=win-x64`

From the project directory (where the `.csproj` lives):

```powershell
dotnet publish .\GhostLogOff.csproj `
  -c Release `
  -p:DeleteExistingFiles=true `
  -o .\publish\win-x64
```

The resulting EXE will be in:

```text
publish\win-x64\GhostLogOff.exe
```

You can then copy that EXE to any compatible Windows x64 server and run it directly.

---

## How it works (high level)

- Runs `query user /server:<server>` and captures the output
- Parses the output to handle both layouts:
  - With session name: `USER SESSIONNAME ID STATE ...`
  - Without session name: `USER ID STATE ...`
- Filters to sessions whose state starts with `Disc` (disconnected)
- Applies optional username filters (`--user`)
- Depending on flags:
  - **`--list`**: just prints the sessions
  - **`--whatif`**: prints what it *would* log off
  - Otherwise: invokes `logoff <id> /server:<server>` for each selected session

Errors and command output are captured and logged so you can see what happened for each session.

---

## Caveats / notes

- Only supports **Windows** (uses Windows-specific commands and APIs).
- Targeted at **RDS/Terminal Services / RDP** session cleanup, not generic process management.
- Requires adequate permissions on the **target server** when using `--server` against remote machines.

---

## License

Choose an appropriate license for your repo, for example:

- [MIT License](https://opensource.org/licenses/MIT)
- [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0)

Example (MIT):

```text
Copyright (c) 2025 Your Name

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the ""Software""), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:
...
```
