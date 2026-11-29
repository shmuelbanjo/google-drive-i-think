using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Server.Sockets;

/// <summary>
/// מחלקת MySocket - מימוש עצמאי של Socket מעל Windows API.
/// בהתאם לקריטריונים שנבחרו:
/// ניהול עצמאי של יצירת הסוקט, התחברות, שליחה, קבלה, סגירה וטיפול בשגיאות
/// תוך שימוש בקריאות מערכת ישירות ל-Windows Sockets API (ws2_32.dll).
/// </summary>
public class MySocket : IDisposable
{
    private static int _wsaInitCount = 0;
    private static readonly object _wsaLock = new();

    private IntPtr _socketHandle = WindowsApi.INVALID_SOCKET;
    private bool _isDisposed = false;
    private string? _remoteEndPoint;

    public bool IsValid => _socketHandle != WindowsApi.INVALID_SOCKET;
    public string? RemoteEndPoint => _remoteEndPoint;

    /// <summary>
    /// אתחול ספריית Winsock של Windows באמצעות WSAStartup
    /// </summary>
    private static void EnsureWsaInitialized()
    {
        lock (_wsaLock)
        {
            if (_wsaInitCount == 0)
            {
                short version = 0x0202; // Winsock 2.2
                int res = WindowsApi.WSAStartup(version, out WindowsApi.WSADATA data);
                if (res != 0)
                {
                    throw new SocketException(res);
                }
            }
            _wsaInitCount++;
        }
    }

    private static void ReleaseWsa()
    {
        lock (_wsaLock)
        {
            if (_wsaInitCount > 0)
            {
                _wsaInitCount--;
                if (_wsaInitCount == 0)
                {
                    WindowsApi.WSACleanup();
                }
            }
        }
    }

    /// <summary>
    /// בנאי ליצירת Socket חדש מסוג TCP
    /// </summary>
    public MySocket()
    {
        EnsureWsaInitialized();
        Create(WindowsApi.AF_INET, WindowsApi.SOCK_STREAM, WindowsApi.IPPROTO_TCP);
    }

    /// <summary>
    /// בנאי פנימי לעטיפת Socket קיים (למשל מתוך Accept)
    /// </summary>
    internal MySocket(IntPtr handle, string remoteEndPoint)
    {
        EnsureWsaInitialized();
        _socketHandle = handle;
        _remoteEndPoint = remoteEndPoint;
    }

    /// <summary>
    /// יצירת ה-Socket באמצעות קריאה ל-Windows API socket()
    /// </summary>
    public void Create(int af = WindowsApi.AF_INET, int type = WindowsApi.SOCK_STREAM, int protocol = WindowsApi.IPPROTO_TCP)
    {
        if (IsValid)
        {
            Close();
        }

        _socketHandle = WindowsApi.socket(af, type, protocol);
        if (_socketHandle == WindowsApi.INVALID_SOCKET)
        {
            int error = WindowsApi.WSAGetLastError();
            throw new InvalidOperationException($"שגיאה ביצירת Socket ב-Windows API: קוד שגיאה {error}");
        }
    }

    /// <summary>
    /// קשירת ה-Socket לכתובת IP ופורט מקומי (עבור שרת) באמצעות bind()
    /// </summary>
    public void Bind(string ip, int port)
    {
        CheckDisposed();

        var addr = new WindowsApi.sockaddr_in
        {
            sin_family = WindowsApi.AF_INET,
            sin_port = WindowsApi.htons((ushort)port),
            sin_addr = new WindowsApi.in_addr
            {
                s_addr = (ip == "0.0.0.0" || string.IsNullOrEmpty(ip))
                    ? WindowsApi.INADDR_ANY
                    : WindowsApi.inet_addr(ip)
            },
            sin_zero = new byte[8]
        };

        if (addr.sin_addr.s_addr == WindowsApi.INADDR_NONE)
        {
            throw new ArgumentException($"כתובת IP לא חוקית: {ip}");
        }

        int addrSize = Marshal.SizeOf(typeof(WindowsApi.sockaddr_in));
        int res = WindowsApi.bind(_socketHandle, ref addr, addrSize);
        if (res == WindowsApi.SOCKET_ERROR)
        {
            int error = WindowsApi.WSAGetLastError();
            throw new SocketException(error);
        }
    }

    /// <summary>
    /// מעבר למצב האזנה לחיבורים נכנסים (עבור שרת) באמצעות listen()
    /// </summary>
    public void Listen(int backlog = 10)
    {
        CheckDisposed();

        int res = WindowsApi.listen(_socketHandle, backlog);
        if (res == WindowsApi.SOCKET_ERROR)
        {
            int error = WindowsApi.WSAGetLastError();
            throw new SocketException(error);
        }
    }

    /// <summary>
    /// קבלת חיבור חדש מלקוח באמצעות accept()
    /// </summary>
    public MySocket Accept()
    {
        CheckDisposed();

        var clientAddr = new WindowsApi.sockaddr_in();
        int addrLen = Marshal.SizeOf(typeof(WindowsApi.sockaddr_in));

        IntPtr clientHandle = WindowsApi.accept(_socketHandle, ref clientAddr, ref addrLen);
        if (clientHandle == WindowsApi.INVALID_SOCKET)
        {
            int error = WindowsApi.WSAGetLastError();
            throw new SocketException(error);
        }

        string clientIp = FormatIp(clientAddr.sin_addr);
        ushort clientPort = WindowsApi.ntohs(clientAddr.sin_port);
        string endpoint = $"{clientIp}:{clientPort}";

        return new MySocket(clientHandle, endpoint);
    }

    /// <summary>
    /// התחברות לשרת יעד (עבור לקוח) באמצעות connect()
    /// </summary>
    public void Connect(string ip, int port)
    {
        CheckDisposed();

        var serverAddr = new WindowsApi.sockaddr_in
        {
            sin_family = WindowsApi.AF_INET,
            sin_port = WindowsApi.htons((ushort)port),
            sin_addr = new WindowsApi.in_addr
            {
                s_addr = WindowsApi.inet_addr(ip)
            },
            sin_zero = new byte[8]
        };

        if (serverAddr.sin_addr.s_addr == WindowsApi.INADDR_NONE)
        {
            throw new ArgumentException($"כתובת IP לא חוקית: {ip}");
        }

        int addrSize = Marshal.SizeOf(typeof(WindowsApi.sockaddr_in));
        int res = WindowsApi.connect(_socketHandle, ref serverAddr, addrSize);
        if (res == WindowsApi.SOCKET_ERROR)
        {
            int error = WindowsApi.WSAGetLastError();
            throw new SocketException(error);
        }

        _remoteEndPoint = $"{ip}:{port}";
    }

    /// <summary>
    /// שליחת נתונים דרך ה-Socket באמצעות send()
    /// </summary>
    public int Send(byte[] buffer, int offset = 0, int count = -1)
    {
        CheckDisposed();

        if (count == -1) count = buffer.Length - offset;
        int totalSent = 0;

        while (totalSent < count)
        {
            byte[] chunk = new byte[count - totalSent];
            Array.Copy(buffer, offset + totalSent, chunk, 0, count - totalSent);

            int sent = WindowsApi.send(_socketHandle, chunk, chunk.Length, 0);
            if (sent == WindowsApi.SOCKET_ERROR)
            {
                int error = WindowsApi.WSAGetLastError();
                throw new SocketException(error);
            }
            if (sent == 0) break;
            totalSent += sent;
        }

        return totalSent;
    }

    /// <summary>
    /// קבלת נתונים דרך ה-Socket באמצעות recv()
    /// </summary>
    public int Receive(byte[] buffer, int offset = 0, int size = -1)
    {
        CheckDisposed();

        if (size == -1) size = buffer.Length - offset;
        byte[] temp = new byte[size];

        int received = WindowsApi.recv(_socketHandle, temp, size, 0);
        if (received == WindowsApi.SOCKET_ERROR)
        {
            int error = WindowsApi.WSAGetLastError();
            throw new SocketException(error);
        }

        if (received > 0)
        {
            Array.Copy(temp, 0, buffer, offset, received);
        }

        return received;
    }

    /// <summary>
    /// קריאת מספר בתים מדויק (שימושי לקבלת כותרות וגודל פאקט)
    /// </summary>
    public byte[] ReceiveExact(int length)
    {
        byte[] result = new byte[length];
        int totalReceived = 0;

        while (totalReceived < length)
        {
            int bytesRead = Receive(result, totalReceived, length - totalReceived);
            if (bytesRead == 0)
            {
                throw new InvalidOperationException("החיבור נסגר טרם קבלת מלוא הנתונים.");
            }
            totalReceived += bytesRead;
        }

        return result;
    }

    /// <summary>
    /// סגירת ה-Socket ושחרור המשאבים באמצעות closesocket()
    /// </summary>
    public void Close()
    {
        if (_socketHandle != WindowsApi.INVALID_SOCKET)
        {
            WindowsApi.closesocket(_socketHandle);
            _socketHandle = WindowsApi.INVALID_SOCKET;
            ReleaseWsa();
        }
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            Close();
            _isDisposed = true;
            GC.SuppressFinalize(this);
        }
    }

    private void CheckDisposed()
    {
        if (_isDisposed || _socketHandle == WindowsApi.INVALID_SOCKET)
        {
            throw new ObjectDisposedException(nameof(MySocket), "ה-Socket סגור או אינו תקף.");
        }
    }

    private static string FormatIp(WindowsApi.in_addr inAddr)
    {
        uint ip = inAddr.s_addr;
        byte b1 = (byte)(ip & 0xFF);
        byte b2 = (byte)((ip >> 8) & 0xFF);
        byte b3 = (byte)((ip >> 16) & 0xFF);
        byte b4 = (byte)((ip >> 24) & 0xFF);
        return $"{b1}.{b2}.{b3}.{b4}";
    }

    ~MySocket()
    {
        Close();
    }
}
