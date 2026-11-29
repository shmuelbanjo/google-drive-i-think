using System.Collections.Concurrent;

namespace Server.Sockets;

/// <summary>
/// שרת ה-TCP של Aura Drive
/// פועל על בסיס השכבות: Server -> Protocol -> My Socket -> Windows API -> TCP
/// </summary>
public class AuraSocketServer
{
    private readonly int _port;
    private readonly string _ip;
    private MySocket? _serverSocket;
    private bool _isRunning = false;
    private readonly ConcurrentBag<MySocket> _connectedClients = new();

    public bool IsRunning => _isRunning;
    public int Port => _port;

    public AuraSocketServer(string ip = "127.0.0.1", int port = 5050)
    {
        _ip = ip;
        _port = port;
    }

    /// <summary>
    /// הפעלת השרת והאזנה לחיבורים
    /// </summary>
    public void Start()
    {
        if (_isRunning) return;

        _serverSocket = new MySocket();
        _serverSocket.Bind(_ip, _port);
        _serverSocket.Listen(10);
        _isRunning = true;

        Console.WriteLine($"[AuraSocketServer] שרת ה-TCP מבוסס Windows API מאזין על {_ip}:{_port}");

        var acceptThread = new Thread(AcceptLoop)
        {
            IsBackground = true,
            Name = "AuraSocketServer-Accept"
        };
        acceptThread.Start();
    }

    private void AcceptLoop()
    {
        while (_isRunning && _serverSocket != null)
        {
            try
            {
                MySocket clientSocket = _serverSocket.Accept();
                _connectedClients.Add(clientSocket);
                Console.WriteLine($"[AuraSocketServer] לקוח חדש התחבר: {clientSocket.RemoteEndPoint}");

                var clientThread = new Thread(() => HandleClient(clientSocket))
                {
                    IsBackground = true,
                    Name = $"Client-{clientSocket.RemoteEndPoint}"
                };
                clientThread.Start();
            }
            catch (Exception ex)
            {
                if (!_isRunning) break;
                Console.WriteLine($"[AuraSocketServer] שגיאה בקבלת לקוח: {ex.Message}");
            }
        }
    }

    private void HandleClient(MySocket clientSocket)
    {
        using (clientSocket)
        {
            try
            {
                // שליחת הודעת פתיחה
                Protocol.SendMessage(clientSocket, "WELCOME", "Aura Drive TCP Socket Server (Windows API ws2_32.dll)");

                while (_isRunning)
                {
                    var message = Protocol.ReceiveMessage(clientSocket);
                    Console.WriteLine($"[AuraSocketServer] פקודה שהתקבלה מ-{clientSocket.RemoteEndPoint}: {message.Command}");

                    switch (message.Command.ToUpperInvariant())
                    {
                        case "PING":
                            Protocol.SendMessage(clientSocket, "PONG", DateTime.UtcNow.ToString("O"));
                            break;

                        case "ECHO":
                            Protocol.SendMessage(clientSocket, "ECHO_REPLY", message.Payload);
                            break;

                        case "STATUS":
                            Protocol.SendMessage(clientSocket, "STATUS_REPLY", "Aura Drive Server is ONLINE. Storage Engine: Local. Network: MySocket/WindowsAPI/TCP.");
                            break;

                        case "DISCONNECT":
                            Protocol.SendMessage(clientSocket, "BYE", "Connection closing");
                            return;

                        default:
                            Protocol.SendMessage(clientSocket, "ERROR", $"Unknown command: {message.Command}");
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AuraSocketServer] הלקוח {clientSocket.RemoteEndPoint} התנתק ({ex.Message})");
            }
        }
    }

    /// <summary>
    /// עצירת השרת ושחרור כל המשאבים
    /// </summary>
    public void Stop()
    {
        _isRunning = false;
        try
        {
            _serverSocket?.Close();
            _serverSocket?.Dispose();
        }
        catch { }

        foreach (var client in _connectedClients)
        {
            try { client.Close(); client.Dispose(); } catch { }
        }

        Console.WriteLine("[AuraSocketServer] שרת ה-TCP נעצר.");
    }
}
