namespace Server.Sockets;

/// <summary>
/// לקוח ה-TCP של Aura Drive
/// פועל על בסיס השכבות: Client -> Protocol -> My Socket -> Windows API -> TCP
/// </summary>
public class AuraSocketClient : IDisposable
{
    private MySocket? _clientSocket;
    private readonly string _serverIp;
    private readonly int _serverPort;

    public bool IsConnected => _clientSocket != null && _clientSocket.IsValid;

    public AuraSocketClient(string serverIp = "127.0.0.1", int serverPort = 5050)
    {
        _serverIp = serverIp;
        _serverPort = serverPort;
    }

    /// <summary>
    /// התחברות לשרת דרך שכבת MySocket מעל Windows API
    /// </summary>
    public void Connect()
    {
        _clientSocket = new MySocket();
        _clientSocket.Connect(_serverIp, _serverPort);

        // קבלת הודעת פתיחה
        var welcome = Protocol.ReceiveMessage(_clientSocket);
        Console.WriteLine($"[AuraSocketClient] מחובר לשרת! הודעת פתיחה: {welcome.Payload}");
    }

    /// <summary>
    /// שליחת פקודת PING ומדידת זמן תגובה
    /// </summary>
    public string Ping()
    {
        EnsureConnected();
        Protocol.SendMessage(_clientSocket!, "PING");
        var response = Protocol.ReceiveMessage(_clientSocket!);
        return response.Payload;
    }

    /// <summary>
    /// שליחת הודעת ECHO
    /// </summary>
    public string Echo(string text)
    {
        EnsureConnected();
        Protocol.SendMessage(_clientSocket!, "ECHO", text);
        var response = Protocol.ReceiveMessage(_clientSocket!);
        return response.Payload;
    }

    /// <summary>
    /// קבלת סטטוס מהשרת
    /// </summary>
    public string GetStatus()
    {
        EnsureConnected();
        Protocol.SendMessage(_clientSocket!, "STATUS");
        var response = Protocol.ReceiveMessage(_clientSocket!);
        return response.Payload;
    }

    /// <summary>
    /// התנתקות מסודרת מהשרת
    /// </summary>
    public void Disconnect()
    {
        if (IsConnected)
        {
            try
            {
                Protocol.SendMessage(_clientSocket!, "DISCONNECT");
            }
            catch { }
            _clientSocket?.Close();
            _clientSocket?.Dispose();
            _clientSocket = null;
        }
    }

    private void EnsureConnected()
    {
        if (!IsConnected)
        {
            throw new InvalidOperationException("הלקוח אינו מחובר לשרת.");
        }
    }

    public void Dispose()
    {
        Disconnect();
    }
}
