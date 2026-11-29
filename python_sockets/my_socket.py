"""
מחלקת MySocket - פייתון
========================
מימוש מחלקת Socket עצמאית המשתמשת ישירות ב-Windows API (ws2_32.dll)
ולא בספריית socket המובנית של פייתון, לפי הגדרות הפרויקט:
"בחרתי ליצור Socket עצמאי מעל Windows API ולא להשתמש ב-Socket המובנה של Python...
My Socket + Windows API + TCP"
"""

import ctypes
from typing import Optional, Tuple
import windows_api as win


_wsa_initialized = False
_wsa_ref_count = 0


def _ensure_wsa_started():
    global _wsa_initialized, _wsa_ref_count
    if not _wsa_initialized:
        data = win.WSADATA()
        res = win.ws2_32.WSAStartup(0x0202, ctypes.byref(data))
        if res != 0:
            raise RuntimeError(f"WSAStartup נכשל עם קוד שגיאה: {res}")
        _wsa_initialized = True
    _wsa_ref_count += 1


def _release_wsa():
    global _wsa_initialized, _wsa_ref_count
    if _wsa_ref_count > 0:
        _wsa_ref_count -= 1
        if _wsa_ref_count == 0 and _wsa_initialized:
            win.ws2_32.WSACleanup()
            _wsa_initialized = False


class MySocket:
    """
    מחלקת Socket עצמאית העוטפת את קריאות מערכת ההפעלה של Windows
    """

    def __init__(self, handle: Optional[int] = None, remote_endpoint: Optional[str] = None):
        _ensure_wsa_started()
        self.remote_endpoint = remote_endpoint
        self._closed = False

        if handle is not None:
            self.handle = handle
        else:
            self.create()

    def create(self, af: int = win.AF_INET, sock_type: int = win.SOCK_STREAM, protocol: int = win.IPPROTO_TCP):
        """
        יצירת Socket באמצעות Windows API socket()
        """
        handle = win.ws2_32.socket(af, sock_type, protocol)
        if handle == win.INVALID_SOCKET:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"שגיאה ביצירת Socket ב-Windows API: {err}")
        self.handle = handle

    def bind(self, ip: str, port: int):
        """
        קשירת ה-Socket לכתובת מקומית באמצעות Windows API bind()
        """
        self._check_closed()
        addr = win.sockaddr_in()
        addr.sin_family = win.AF_INET
        addr.sin_port = win.ws2_32.htons(port)

        if ip == "0.0.0.0" or not ip:
            addr.sin_addr.s_addr = win.INADDR_ANY
        else:
            s_addr = win.ws2_32.inet_addr(ip.encode("ascii"))
            if s_addr == win.INADDR_NONE:
                raise ValueError(f"כתובת IP לא חוקית: {ip}")
            addr.sin_addr.s_addr = s_addr

        res = win.ws2_32.bind(self.handle, ctypes.byref(addr), ctypes.sizeof(addr))
        if res == win.SOCKET_ERROR:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"bind() נכשל עם שגיאה: {err}")

    def listen(self, backlog: int = 10):
        """
        מעבר להאזנה לחיבורים באמצעות Windows API listen()
        """
        self._check_closed()
        res = win.ws2_32.listen(self.handle, backlog)
        if res == win.SOCKET_ERROR:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"listen() נכשל עם שגיאה: {err}")

    def accept(self) -> Tuple['MySocket', str]:
        """
        קבלת חיבור מלקוח באמצעות Windows API accept()
        """
        self._check_closed()
        client_addr = win.sockaddr_in()
        addr_len = ctypes.c_int(ctypes.sizeof(client_addr))

        client_handle = win.ws2_32.accept(
            self.handle,
            ctypes.byref(client_addr),
            ctypes.byref(addr_len)
        )

        if client_handle == win.INVALID_SOCKET:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"accept() נכשל עם שגיאה: {err}")

        ip_raw = client_addr.sin_addr.s_addr
        b1 = ip_raw & 0xFF
        b2 = (ip_raw >> 8) & 0xFF
        b3 = (ip_raw >> 16) & 0xFF
        b4 = (ip_raw >> 24) & 0xFF
        client_ip = f"{b1}.{b2}.{b3}.{b4}"
        client_port = win.ws2_32.ntohs(client_addr.sin_port)
        endpoint = f"{client_ip}:{client_port}"

        return MySocket(handle=client_handle, remote_endpoint=endpoint), endpoint

    def connect(self, ip: str, port: int):
        """
        חיבור לשרת באמצעות Windows API connect()
        """
        self._check_closed()
        server_addr = win.sockaddr_in()
        server_addr.sin_family = win.AF_INET
        server_addr.sin_port = win.ws2_32.htons(port)

        s_addr = win.ws2_32.inet_addr(ip.encode("ascii"))
        if s_addr == win.INADDR_NONE:
            raise ValueError(f"כתובת IP לא חוקית: {ip}")
        server_addr.sin_addr.s_addr = s_addr

        res = win.ws2_32.connect(self.handle, ctypes.byref(server_addr), ctypes.sizeof(server_addr))
        if res == win.SOCKET_ERROR:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"connect() לכתובת {ip}:{port} נכשל עם שגיאה: {err}")

        self.remote_endpoint = f"{ip}:{port}"

    def send(self, data: bytes) -> int:
        """
        שליחת נתונים באמצעות Windows API send()
        """
        self._check_closed()
        total_sent = 0
        total_len = len(data)

        while total_sent < total_len:
            chunk = data[total_sent:]
            buf = ctypes.create_string_buffer(chunk)
            sent = win.ws2_32.send(self.handle, buf, len(chunk), 0)

            if sent == win.SOCKET_ERROR:
                err = win.ws2_32.WSAGetLastError()
                raise OSError(err, f"send() נכשל עם שגיאה: {err}")
            if sent == 0:
                break
            total_sent += sent

        return total_sent

    def recv(self, bufsize: int = 4096) -> bytes:
        """
        קבלת נתונים באמצעות Windows API recv()
        """
        self._check_closed()
        buf = ctypes.create_string_buffer(bufsize)
        received = win.ws2_32.recv(self.handle, buf, bufsize, 0)

        if received == win.SOCKET_ERROR:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"recv() נכשל עם שגיאה: {err}")

        if received == 0:
            return b""

        return buf.raw[:received]

    def recv_exact(self, length: int) -> bytes:
        """
        קבלת מספר בתים מדויק (שימושי לקבלת כותרות Framing)
        """
        chunks = []
        bytes_received = 0
        while bytes_received < length:
            chunk = self.recv(length - bytes_received)
            if not chunk:
                raise ConnectionResetError("החיבור נסגר טרם קבלת כל המידע.")
            chunks.append(chunk)
            bytes_received += len(chunk)
        return b"".join(chunks)

    def close(self):
        """
        סגירת ה-Socket באמצעות Windows API closesocket()
        """
        if not self._closed and getattr(self, "handle", win.INVALID_SOCKET) != win.INVALID_SOCKET:
            win.ws2_32.closesocket(self.handle)
            self.handle = win.INVALID_SOCKET
            self._closed = True
            _release_wsa()

    def _check_closed(self):
        if self._closed or self.handle == win.INVALID_SOCKET:
            raise ValueError("ה-Socket סגור.")

    def __enter__(self):
        return self

    def __exit__(self, exc_type, exc_val, exc_tb):
        self.close()

    def __del__(self):
        try:
            self.close()
        except:
            pass
