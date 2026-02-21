using System.Collections.Generic;

namespace MachiKoro.Common;

// --- requests ---
public sealed class HelloReq { public string username { get; set; } = ""; }
public sealed class RoomCreateReq { public int maxPlayers { get; set; } = 4; }
public sealed class RoomJoinReq { public string roomId { get; set; } = ""; }
public sealed class ReadyReq { public bool ready { get; set; } = true; }
public sealed class RollReq { public int diceCount { get; set; } = 1; }
public sealed class BuyReq { public string card { get; set; } = ""; }

// --- responses / dtos ---
public sealed class RoomOk { public string roomId { get; set; } = ""; }
public sealed class RollRes { public int d1 { get; set; } public int d2 { get; set; } public int sum { get; set; } }

public sealed class PlayerDto
{
    public string name { get; set; } = "";
    public int coins { get; set; }
    public Dictionary<string,int> cards { get; set; } = new();
    public Dictionary<string,bool> landmarks { get; set; } = new();
    public bool ready { get; set; }
}

public sealed class GameStateDto
{
    public string roomId { get; set; } = "";
    public bool started { get; set; }
    public string currentPlayer { get; set; } = "";
    public int lastRollSum { get; set; }
    public Dictionary<string,int> market { get; set; } = new();
    public List<PlayerDto> players { get; set; } = new();
    public string info { get; set; } = "";
}
