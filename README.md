Intellegent System Optimiser

This solution contains a .NET 6 console application that enumerates and displays items matching these categories (read-only):

1. Unnecessary Windows Features (Optional Features)
2. Accumulated Junk Files (temporary, large, or old files)
3. Startup Apps (Registry and Startup folder entries)
4. Background Apps (running processes that are not system-critical)

Important: The application only lists items. It does not delete, disable, or modify anything.

To build and run:
- Open the solution folder in Visual Studio or run `dotnet build` and `dotnet run` from the project folder.

Notes:
- Some enumerations may require elevated permissions or return limited results when not run as Administrator.
- The discovery logic is implemented in the Enumerators folder.
