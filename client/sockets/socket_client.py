"""
לקוח ה-Socket של Aura Drive (תיקיית לקוח)
=========================================
Client -> Protocol -> My Socket -> Windows API -> TCP
"""

import sys
import time
from .my_socket import MySocket
from .protocol import Protocol


class AuraSocketClient:
    def __init__(self, host: str = "127.0.0.1", port: int = 5050):
        self.host = host
        self.port = port
        self.sock: MySocket = None

    def connect(self):
        self.sock = MySocket()
        self.sock.connect(self.host, self.port)
        cmd, welcome = Protocol.recv_message(self.sock)
        return cmd, welcome

    def ping(self) -> float:
        t0 = time.time()
        Protocol.send_message(self.sock, "PING")
        cmd, payload = Protocol.recv_message(self.sock)
        latency = (time.time() - t0) * 1000
        return latency

    def echo(self, text: str) -> str:
        Protocol.send_message(self.sock, "ECHO", text)
        cmd, payload = Protocol.recv_message(self.sock)
        return payload

    def status(self) -> str:
        Protocol.send_message(self.sock, "STATUS")
        cmd, payload = Protocol.recv_message(self.sock)
        return payload

    def disconnect(self):
        if self.sock:
            try:
                Protocol.send_message(self.sock, "DISCONNECT")
            except:
                pass
            self.sock.close()
            self.sock = None
