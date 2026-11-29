"""
שכבת הפרוטוקול (Protocol) בפייתון
=================================
אחראית על אריזת ופירוק הודעות (Framing) מעל שכבת MySocket.
המבנה:
[ 4 בתים אורך בגודל Big-Endian ][ גוף ההודעה בפורמט JSON / UTF-8 ]
"""

import struct
import json
import time
from typing import Tuple, Dict, Any
from my_socket import MySocket

HEADER_SIZE = 4  # 4 בתים לציון גודל ההודעה


class Protocol:
    @staticmethod
    def pack(command: str, payload: str = "") -> bytes:
        """
        אריזת הודעה לחבילת מידע מוכנה לשליחה מעל TCP
        """
        data_dict: Dict[str, Any] = {
            "command": command,
            "payload": payload,
            "timestamp": int(time.time() * 1000)
        }
        body_bytes = json.dumps(data_dict).encode("utf-8")
        header = struct.pack(">I", len(body_bytes))
        return header + body_bytes

    @staticmethod
    def send_message(sock: MySocket, command: str, payload: str = ""):
        """
        שליחת הודעה מלאה דרך הסוקט העצמאי
        """
        frame = Protocol.pack(command, payload)
        sock.send(frame)

    @staticmethod
    def recv_message(sock: MySocket) -> Tuple[str, str]:
        """
        קבלת הודעה מלאה ומפורקת מתוך הסוקט העצמאי
        מחזירה (command, payload)
        """
        header_bytes = sock.recv_exact(HEADER_SIZE)
        body_length = struct.unpack(">I", header_bytes)[0]

        if body_length <= 0 or body_length > 10 * 1024 * 1024:
            raise ValueError(f"גודל הודעה לא תקין: {body_length}")

        body_bytes = sock.recv_exact(body_length)
        data_dict = json.loads(body_bytes.decode("utf-8"))

        return data_dict.get("command", "UNKNOWN"), data_dict.get("payload", "")
