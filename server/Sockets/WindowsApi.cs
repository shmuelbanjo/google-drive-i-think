using System.Runtime.InteropServices;

namespace Server.Sockets;

/// <summary>
/// שכבת ה-Windows API: עטיפה ישירה לפונקציות הרשת של מערכת ההפעלה מתוך ws2_32.dll (Winsock2).
/// שכבה זו עונה במדויק על תרשים המערכת:
/// Application -> My Socket -> Windows API -> TCP -> Network
/// </summary>
public static class WindowsApi
{
    private const string Ws2_32 = "ws2_32.dll";

    // קבועים מפרוטוקול Winsock
    public const int AF_INET = 2;        // IPv4
    public const int SOCK_STREAM = 1;   // פרוטוקול זרימה מבוסס חיבור (TCP)
    public const int SOCK_DGRAM = 2;    // פרוטוקול Datagram (UDP)
    public const int IPPROTO_TCP = 6;   // TCP
    public const int IPPROTO_UDP = 17;  // UDP

    public static readonly IntPtr INVALID_SOCKET = (IntPtr)(-1);
    public const int SOCKET_ERROR = -1;
    public const uint INADDR_ANY = 0x00000000;
    public const uint INADDR_NONE = 0xFFFFFFFF;

    [StructLayout(LayoutKind.Sequential)]
    public struct WSADATA
    {
        public short wVersion;
        public short wHighVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string szDescription;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)]
        public string szSystemStatus;
        public ushort iMaxSockets;
        public ushort iMaxUdpDg;
        public IntPtr lpVendorInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct in_addr
    {
        public uint s_addr;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct sockaddr_in
    {
        public short sin_family;
        public ushort sin_port;
        public in_addr sin_addr;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        public byte[] sin_zero;
    }

    // ---------- קריאות מערכת של Windows Sockets (Winsock) ----------

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern int WSAStartup(short wVersionRequested, out WSADATA lpWSAData);

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern int WSACleanup();

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern IntPtr socket(int af, int type, int protocol);

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern int bind(IntPtr s, ref sockaddr_in name, int namelen);

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern int listen(IntPtr s, int backlog);

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern IntPtr accept(IntPtr s, ref sockaddr_in addr, ref int addrlen);

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern int connect(IntPtr s, ref sockaddr_in name, int namelen);

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern int send(IntPtr s, byte[] buf, int len, int flags);

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern int recv(IntPtr s, byte[] buf, int len, int flags);

    [DllImport(Ws2_32, SetLastError = true)]
    public static extern int closesocket(IntPtr s);

    [DllImport(Ws2_32)]
    public static extern int WSAGetLastError();

    [DllImport(Ws2_32)]
    public static extern uint inet_addr(string cp);

    [DllImport(Ws2_32)]
    public static extern ushort htons(ushort hostshort);

    [DllImport(Ws2_32)]
    public static extern ushort ntohs(ushort netshort);

    [DllImport(Ws2_32)]
    public static extern IntPtr inet_ntoa(in_addr inAddr);
}
