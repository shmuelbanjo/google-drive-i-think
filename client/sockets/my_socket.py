"""
שכבת MySocket בלקוח (Client MySocket Layer)
============================================
מימוש מחלקת ה-Socket העצמאית של הלקוח המשתמשת ב-Windows API
ומבצעת את כל פעולות התקשורת ללא תלות בספריית socket המובנית.
"""

import ctypes
from typing import Optional
from . import windows_api as win

_wsa_initialized = False


def _ensure_wsa():
    global _wsa_initialized
    if not _wsa_initialized:
        data = win.WSADATA()
        res = win.ws2_32.WSAStartup(0x0202, ctypes.byref(data))
        if res != 0:
            raise RuntimeError(f"WSAStartup נכשל עם קוד: {res}")
        _wsa_initialized = True


class MySocket:
    def __init__(self):
        _ensure_wsa()
        self.handle = win.INVALID_SOCKET
        self.remote_endpoint: Optional[str] = None
        self._closed = False
        self.create()

    def create(self):
        handle = win.ws2_32.socket(win.AF_INET, win.SOCK_STREAM, win.IPPROTO_TCP)
        if handle == win.INVALID_SOCKET:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"יצירת Socket נכשלה: {err}")
        self.handle = handle

    def connect(self, ip: str, port: int):
        self._check()
        addr = win.sockaddr_in()
        addr.sin_family = win.AF_INET
        addr.sin_port = win.ws2_32.htons(port)

        s_addr = win.ws2_32.inet_addr(ip.encode("ascii"))
        if s_addr == win.INADDR_NONE:
            raise ValueError(f"כתובת IP לא חוקית: {ip}")
        addr.sin_addr.s_addr = s_addr

        res = win.ws2_32.connect(self.handle, ctypes.byref(addr), ctypes.sizeof(addr))
        if res == win.SOCKET_ERROR:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"החיבור ל-{ip}:{port} נכשל עם שגיאה: {err}")

        self.remote_endpoint = f"{ip}:{port}"

    def send(self, data: bytes) -> int:
        self._check()
        total = 0
        while total < len(data):
            chunk = data[total:]
            buf = ctypes.create_string_buffer(chunk)
            sent = win.ws2_32.send(self.handle, buf, len(chunk), 0)
            if sent == win.SOCKET_ERROR:
                err = win.ws2_32.WSAGetLastError()
                raise OSError(err, f"send() נכשל: {err}")
            if sent == 0:
                break
            total += sent
        return total

    def recv(self, bufsize: int = 4096) -> bytes:
        self._check()
        buf = ctypes.create_string_buffer(bufsize)
        received = win.ws2_32.recv(self.handle, buf, bufsize, 0)
        if received == win.SOCKET_ERROR:
            err = win.ws2_32.WSAGetLastError()
            raise OSError(err, f"recv() נכשל: {err}")
        if received == 0:
            return b""
        return buf.raw[:received]

    def recv_exact(self, length: int) -> bytes:
        chunks = []
        received = 0
        while received < length:
            chunk = self.recv(length - received)
            if not chunk:
                raise ConnectionResetError("החיבור נסגר ע\"י השרת.")
            chunks.append(chunk)
            received += len(chunk)
        return b"".join(chunks)

    def close(self):
        if not self._closed and self.handle != win.INVALID_SOCKET:
            win.ws2_32.closesocket(self.handle)
            self.handle = win.INVALID_SOCKET
            self._closed = True

    def _check(self):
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
