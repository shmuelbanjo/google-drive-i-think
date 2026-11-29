"""
שרת TCP ב-Python מבוסס MySocket + Windows API
==============================================
מימוש שרת עצמאי המאזין לחיבורים ומטפל בלקוחות מרובים.
מבנה השכבות:
Server -> Protocol -> My Socket -> Windows API -> TCP
"""

import threading
import sys
from my_socket import MySocket
from protocol import Protocol

HOST = "127.0.0.1"
PORT = 5050


def handle_client(client_sock: MySocket, client_addr: str):
    print(f"[Server] לקוח מחובר מכתובת: {client_addr}")
    try:
        # שליחת הודעת פתיחה
        Protocol.send_message(client_sock, "WELCOME", "Aura Drive Python TCP Server (MySocket + Windows API)")

        while True:
            cmd, payload = Protocol.recv_message(client_sock)
            print(f"[Server] התקבלה פקודה: {cmd} | נתונים: {payload}")

            cmd_upper = cmd.upper()
            if cmd_upper == "PING":
                Protocol.send_message(client_sock, "PONG", "Pong from Python Server")
            elif cmd_upper == "ECHO":
                Protocol.send_message(client_sock, "ECHO_REPLY", payload)
            elif cmd_upper == "STATUS":
                status = "Aura Drive System: ONLINE (Python Server, Windows API ws2_32.dll, TCP)"
                Protocol.send_message(client_sock, "STATUS_REPLY", status)
            elif cmd_upper == "DISCONNECT":
                Protocol.send_message(client_sock, "BYE", "Goodbye")
                break
            else:
                Protocol.send_message(client_sock, "ERROR", f"פקודה לא מוכרת: {cmd}")
    except (ConnectionResetError, OSError) as e:
        print(f"[Server] הלקוח {client_addr} נותק ({e})")
    finally:
        client_sock.close()
        print(f"[Server] החיבור עם {client_addr} נסגר.")


def start_server(host: str = HOST, port: int = PORT):
    server_sock = MySocket()
    server_sock.bind(host, port)
    server_sock.listen(10)
    print(f"==================================================")
    print(f" שרת Aura Drive TCP פועל על {host}:{port}")
    print(f" מבוסס: My Socket + Windows API (ws2_32.dll) + TCP")
    print(f"==================================================")

    try:
        while True:
            client_sock, client_addr = server_sock.accept()
            t = threading.Thread(target=handle_client, args=(client_sock, client_addr), daemon=True)
            t.start()
    except KeyboardInterrupt:
        print("\n[Server] עצירת השרת...")
    finally:
        server_sock.close()


if __name__ == "__main__":
    port = int(sys.argv[1]) if len(sys.argv) > 1 else PORT
    start_server(PORT=port)
