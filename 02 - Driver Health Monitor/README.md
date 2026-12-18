# Driver Health Monitor (advanced)

Shows the state of your drivers, temperature sensors and drives. **It only looks: it never installs or changes a driver.**
Drivers are the software that lets Windows use your graphics, sound, Wi-Fi and other devices. Most people only need
**PC health** in [Utility Suite](../README.md).

## Running it

Build the suite first, as described in the [main README](../README.md#install-it). Then, from the main folder:

```powershell
dotnet run --project "02 - Driver Health Monitor"
```

Type a number and press Enter, or `0` to leave. To skip the menu, add a command:
`dotnet run --project "02 - Driver Health Monitor" -- diskhealth`

| Menu | Command | What it shows |
| --- | --- | --- |
| 1 | (menu only) | Every installed driver, pointing out unsigned ones |
| 2 | `temperature` | Windows' basic temperature sensors |
| 3 | `diskhealth` | Whether a drive predicts its own failure |
| 4 | (menu only) | Which driver was involved in a crash |
| 5 | `driverupdates` | Driver updates offered by Windows Update. Can take a few minutes |

## What the results mean

- **An unsigned driver** isn't always bad, but it's worth checking. Get drivers from Windows Update or your PC maker's
  website, never from "driver updater" adverts.
- **A drive that predicts failure:** copy your important files somewhere safe right away.
- **No temperature or drive data** is common. Many PCs don't share it, or only with administrators. It isn't a fault.
- **Option 4** needs a crash file and the extra tool described in the [Crash Analyzer README](../04%20-%20Crash%20Analyzer/README.md).

## Still to do

- Richer temperatures, through LibreHardwareMonitor
- Detailed drive values, through `smartctl`
