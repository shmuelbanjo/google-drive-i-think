"""
שכבת הפרוטוקול בלקוח (Client Protocol Layer)
============================================
אחראית על אריזת ופירוק הודעות (Framing) בהתאם למבנה שרת ה-TCP.
"""

import struct
import json
import time
from typing import Tuple, Dict, Any
from .my_socket import MySocket

HEADER_SIZE = 4


class Protocol:
    @staticmethod
    def pack(command: str, payload: str = "") -> bytes:
        data_dict: Dict[str, Any] = {
            "Command": command,
            "Payload": payload,
            "Timestamp": int(time.time() * 1000)
        }
        body = json.dumps(data_dict).encode("utf-8")
        header = struct.pack(">I", len(body))
        return header + body

    @staticmethod
    def send_message(sock: MySocket, command: str, payload: str = ""):
        frame = Protocol.pack(command, payload)
        sock.send(frame)

    @staticmethod
    def recv_message(sock: MySocket) -> Tuple[str, str]:
        header = sock.recv_exact(HEADER_SIZE)
        length = struct.unpack(">I", header)[0]
        body = sock.recv_exact(length)
        data = json.loads(body.decode("utf-8"))
        return data.get("Command", "UNKNOWN"), data.get("Payload", "")
