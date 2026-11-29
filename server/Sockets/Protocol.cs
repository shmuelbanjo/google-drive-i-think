using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace Server.Sockets;

/// <summary>
/// שכבת הפרוטוקול (Protocol) במבנה:
/// Client / Server -> Protocol -> My Socket -> Windows API -> TCP
/// אחראית על הגדרת מבנה ההודעות, אריזה (Packing), פריקה (Unpacking)
/// ופתרון בעיית ה-Framing של TCP (מניעת פיצול או איחוד הודעות בזרם הבתים).
/// </summary>
public static class Protocol
{
    // מבנה הודעה מבוסס Header באורך 4 בתים (Big Endian) המציין את אורך גוף ההודעה
    public const int HeaderSize = 4;

    public class MessagePacket
    {
        public string Command { get; set; } = string.Empty;
        public string Payload { get; set; } = string.Empty;
        public long Timestamp { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }

    /// <summary>
    /// אריזת פקודה ונתונים לחבילת מידע מוכנה לשליחה מעל TCP
    /// [ 4 בתים אורך ][ גוף ההודעה ב-UTF-8 ]
    /// </summary>
    public static byte[] Pack(string command, string payload = "")
    {
        var packet = new MessagePacket
        {
            Command = command,
            Payload = payload,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };

        string json = JsonSerializer.Serialize(packet);
        byte[] bodyBytes = Encoding.UTF8.GetBytes(json);

        byte[] frame = new byte[HeaderSize + bodyBytes.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, HeaderSize), bodyBytes.Length);
        Array.Copy(bodyBytes, 0, frame, HeaderSize, bodyBytes.Length);

        return frame;
    }

    /// <summary>
    /// שליחת הודעה מלאה דרך שכבת MySocket
    /// </summary>
    public static void SendMessage(MySocket socket, string command, string payload = "")
    {
        byte[] frame = Pack(command, payload);
        socket.Send(frame);
    }

    /// <summary>
    /// קבלת הודעה מפורקת מתוך שכבת MySocket תוך הקפדה על קריאת כל גוף ההודעה
    /// </summary>
    public static MessagePacket ReceiveMessage(MySocket socket)
    {
        // 1. קריאת הכותרת (גודל הפאקט)
        byte[] headerBytes = socket.ReceiveExact(HeaderSize);
        int bodyLength = BinaryPrimitives.ReadInt32BigEndian(headerBytes);

        if (bodyLength <= 0 || bodyLength > 10 * 1024 * 1024) // מקסימום 10MB להגנה
        {
            throw new InvalidOperationException($"גודל חבילת מידע אינו תקין: {bodyLength} בתים");
        }

        // 2. קריאת גוף ההודעה המדויק
        byte[] bodyBytes = socket.ReceiveExact(bodyLength);
        string json = Encoding.UTF8.GetString(bodyBytes);

        var packet = JsonSerializer.Deserialize<MessagePacket>(json);
        return packet ?? new MessagePacket { Command = "UNKNOWN" };
    }
}
