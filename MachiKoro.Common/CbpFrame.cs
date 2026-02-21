using System;

namespace MachiKoro.Common;

public sealed class CbpFrame
{
    public string Type { get; set; } = "";
    public string RequestId { get; set; } = Guid.NewGuid().ToString();
    public string RoomId { get; set; } = "";
    public string From { get; set; } = "";
    public string BodyJson { get; set; } = "";
}
