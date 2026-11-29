"""
שכבת ה-Windows API בפייתון
===========================
מימוש עטיפה ישירה לפונקציות מערכת ההפעלה מתוך ws2_32.dll (Winsock2) באמצעות ctypes.
בהתאם למבנה הפרויקט:
Application -> My Socket -> Windows API -> TCP -> Network
"""

import ctypes
from ctypes import wintypes

# טעינת ספריית Winsock של Windows
ws2_32 = ctypes.windll.ws2_32

# קבועים
AF_INET = 2        # IPv4
SOCK_STREAM = 1   # TCP
SOCK_DGRAM = 2    # UDP
IPPROTO_TCP = 6   # TCP Protocol
IPPROTO_UDP = 17  # UDP Protocol

# במערכות 64-ביט מזהה Socket הוא בגודל 64 ביט (UINT_PTR)
SOCKET_TYPE = ctypes.c_size_t
INVALID_SOCKET = SOCKET_TYPE(~0).value
SOCKET_ERROR = -1
INADDR_ANY = 0x00000000
INADDR_NONE = 0xFFFFFFFF


class WSADATA(ctypes.Structure):
    _fields_ = [
        ("wVersion", wintypes.WORD),
        ("wHighVersion", wintypes.WORD),
        ("szDescription", ctypes.c_char * 257),
        ("szSystemStatus", ctypes.c_char * 129),
        ("iMaxSockets", wintypes.USHORT),
        ("iMaxUdpDg", wintypes.USHORT),
        ("lpVendorInfo", ctypes.c_char_p),
    ]


class in_addr(ctypes.Structure):
    _fields_ = [("s_addr", ctypes.c_uint32)]


class sockaddr_in(ctypes.Structure):
    _fields_ = [
        ("sin_family", ctypes.c_short),
        ("sin_port", ctypes.c_ushort),
        ("sin_addr", in_addr),
        ("sin_zero", ctypes.c_char * 8),
    ]


# הגדרת סוגי משתנים (argtypes / restype) לפונקציות Winsock2
ws2_32.WSAStartup.argtypes = [wintypes.WORD, ctypes.POINTER(WSADATA)]
ws2_32.WSAStartup.restype = ctypes.c_int

ws2_32.WSACleanup.argtypes = []
ws2_32.WSACleanup.restype = ctypes.c_int

ws2_32.socket.argtypes = [ctypes.c_int, ctypes.c_int, ctypes.c_int]
ws2_32.socket.restype = SOCKET_TYPE

ws2_32.bind.argtypes = [SOCKET_TYPE, ctypes.POINTER(sockaddr_in), ctypes.c_int]
ws2_32.bind.restype = ctypes.c_int

ws2_32.listen.argtypes = [SOCKET_TYPE, ctypes.c_int]
ws2_32.listen.restype = ctypes.c_int

ws2_32.accept.argtypes = [SOCKET_TYPE, ctypes.POINTER(sockaddr_in), ctypes.POINTER(ctypes.c_int)]
ws2_32.accept.restype = SOCKET_TYPE

ws2_32.connect.argtypes = [SOCKET_TYPE, ctypes.POINTER(sockaddr_in), ctypes.c_int]
ws2_32.connect.restype = ctypes.c_int

ws2_32.send.argtypes = [SOCKET_TYPE, ctypes.c_char_p, ctypes.c_int, ctypes.c_int]
ws2_32.send.restype = ctypes.c_int

ws2_32.recv.argtypes = [SOCKET_TYPE, ctypes.c_char_p, ctypes.c_int, ctypes.c_int]
ws2_32.recv.restype = ctypes.c_int

ws2_32.closesocket.argtypes = [SOCKET_TYPE]
ws2_32.closesocket.restype = ctypes.c_int

ws2_32.WSAGetLastError.argtypes = []
ws2_32.WSAGetLastError.restype = ctypes.c_int

ws2_32.inet_addr.argtypes = [ctypes.c_char_p]
ws2_32.inet_addr.restype = ctypes.c_uint32

ws2_32.htons.argtypes = [ctypes.c_ushort]
ws2_32.htons.restype = ctypes.c_ushort

ws2_32.ntohs.argtypes = [ctypes.c_ushort]
ws2_32.ntohs.restype = ctypes.c_ushort
