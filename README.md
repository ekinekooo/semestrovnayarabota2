# MachiKoroNet (TCP + Async + Custom Protocol)

## Projects
- MachiKoro.Common: CBP/1.0 frame + codec + DTO models
- MachiKoro.Server: TCP socket server, rooms + turn-based MVP Machi Koro logic
- MachiKoro.Client.WinForms: WinForms client (presentation UI)

## Run
The WinForms UI is **Windows-only**.

From the repo root:

```bash
# Server (default port 5050)
dotnet run --project MachiKoro.Server -- 5050

```

If you want a solution file for JetBrains Rider / VS Code C# / etc:
- `MachiKoro.sln` (includes WinForms project too)

### Server
`dotnet run --project MachiKoro.Server -- 5050`


### WinForms client
Run `MachiKoro.Client.WinForms` from Visual Studio.

> Note: WinForms client runs only on Windows.
> (to keep the solution consistent) but it won't launch there.

## MVP Rules
- Start coins: 3
- Start cards: Wheat Field x1, Bakery x1
- Dice: 1 (server-side)
- Cards:
  - Wheat Field (1): everyone +1 per card
  - Ranch (2): everyone +1 per card
  - Bakery (2-3): active +1 per card
  - Cafe (3): others take 1 per Cafe from active
  - Convenience Store (4): active +3 per card
  - Forest (5): everyone +1 per card

## Windows quick start
1)dotnet restore MachiKoro.sln
2)dotnet build MachiKoro.sln
3)dotnet run --project MachiKoro.Server -- 5050
4}dotnet run --project MachiKoro.Client.WinForms
