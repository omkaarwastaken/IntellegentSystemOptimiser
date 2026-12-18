# Background Process Intelligence (advanced)

Shows what's running on your PC, who made it, and whether anything about it looks unusual. Most people only need
**Unused apps** in [Utility Suite](../README.md).

## Running it

Build the suite first, as described in the [main README](../README.md#install-it). Then, from the main folder:

```powershell
dotnet run --project "03 - Background Process Intelligence"
```

Type a number and press Enter, or `0` to leave. To skip the menu, add a command:
`dotnet run --project "03 - Background Process Intelligence" -- scan`

| Menu | Command | What it does |
| --- | --- | --- |
| 1 | `scan` | Watches for 2 minutes, then offers to close idle background apps |
| 2 | (menu only) | Lists everything running, with a description and suspicion level. Changes nothing |
| 3 | `history <name>` | Records one program's processor and memory use for 30 seconds. Changes nothing |
| 4 | `close <pid>` | Closes one program by its ID number, shown in the list and in Task Manager under **Details** |

Closing needs you to type `CLOSE`. If the program doesn't respond, forcing it needs a separate `FORCE`, which can lose
unsaved work. Anything else cancels.

## Good to know

- **The suspicion level is only a hint,** based on the program's digital signature and where it's stored. A high level doesn't
  prove a program is harmful. If you're worried, run a virus scan.
- It refuses to close Windows, security software, drivers, background programs from Microsoft, and anything it can't
  identify. The rules are in `Shared\ProcessSafety`.
- Nothing is sent online. The code includes a VirusTotal lookup, but it isn't switched on.

## Still to do

- A way to opt in to the VirusTotal lookup
