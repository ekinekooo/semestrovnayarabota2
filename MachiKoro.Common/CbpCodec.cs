using System;
using System.Collections.Generic;
using System.Text;

namespace MachiKoro.Common;

public static class CbpCodec
{
    private static readonly Encoding Enc = new UTF8Encoding(false);

    public static byte[] Encode(CbpFrame f)
    {
        var bodyBytes = Enc.GetBytes(f.BodyJson ?? "");
        var header =
            "CBP/1.0\r\n" +
            $"Type: {f.Type}\r\n" +
            $"RequestId: {f.RequestId}\r\n" +
            $"RoomId: {f.RoomId}\r\n" +
            $"From: {f.From}\r\n" +
            $"Length: {bodyBytes.Length}\r\n" +
            "\r\n";

        var headerBytes = Enc.GetBytes(header);
        var packet = new byte[headerBytes.Length + bodyBytes.Length];
        Buffer.BlockCopy(headerBytes, 0, packet, 0, headerBytes.Length);
        Buffer.BlockCopy(bodyBytes, 0, packet, headerBytes.Length, bodyBytes.Length);
        return packet;
    }

    public static bool TryExtractFrame(List<byte> buffer, out CbpFrame frame)
    {
        frame = new CbpFrame();

        int headerEnd = IndexOf(buffer, new byte[] { 13, 10, 13, 10 });
        if (headerEnd < 0) return false;

        var headerBytes = buffer.GetRange(0, headerEnd).ToArray();
        var headerText = Enc.GetString(headerBytes);

        if (!TryParseHeader(headerText, out var type, out var req, out var roomId, out var from, out var length))
            return false;

        int bodyStart = headerEnd + 4;
        if (buffer.Count < bodyStart + length) return false;

        var bodyBytes = buffer.GetRange(bodyStart, length).ToArray();
        var bodyJson = Enc.GetString(bodyBytes);

        buffer.RemoveRange(0, bodyStart + length);

        frame = new CbpFrame
        {
            Type = type,
            RequestId = req,
            RoomId = roomId,
            From = from,
            BodyJson = bodyJson
        };
        return true;
    }

    private static bool TryParseHeader(string headerText,
        out string type, out string reqId, out string roomId, out string from, out int length)
    {
        type = reqId = roomId = from = "";
        length = 0;

        var lines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
        if (lines.Length < 2) return false;
        if (!lines[0].Trim().Equals("CBP/1.0", StringComparison.Ordinal)) return false;

        foreach (var line in lines)
        {
            if (line.StartsWith("Type:", StringComparison.OrdinalIgnoreCase))
                type = line.Substring(5).Trim();
            else if (line.StartsWith("RequestId:", StringComparison.OrdinalIgnoreCase))
                reqId = line.Substring(10).Trim();
            else if (line.StartsWith("RoomId:", StringComparison.OrdinalIgnoreCase))
                roomId = line.Substring(7).Trim();
            else if (line.StartsWith("From:", StringComparison.OrdinalIgnoreCase))
                from = line.Substring(5).Trim();
            else if (line.StartsWith("Length:", StringComparison.OrdinalIgnoreCase))
            {
                var v = line.Substring(7).Trim();
                if (!int.TryParse(v, out length)) return false;
                if (length < 0) return false;
            }
        }

        return !string.IsNullOrWhiteSpace(type) && !string.IsNullOrWhiteSpace(reqId);
    }

    private static int IndexOf(List<byte> haystack, byte[] needle)
    {
        if (needle.Length == 0) return 0;
        for (int i = 0; i <= haystack.Count - needle.Length; i++)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j]) { ok = false; break; }
            }
            if (ok) return i;
        }
        return -1;
    }
}
