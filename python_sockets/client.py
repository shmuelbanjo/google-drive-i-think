"""
לקוח TCP ב-Python מבוסס MySocket + Windows API
==============================================
מבנה השכבות:
Client -> Protocol -> My Socket -> Windows API -> TCP
"""

import sys
from my_socket import MySocket
from protocol import Protocol

HOST = "127.0.0.1"
PORT = 5050


def run_client(host: str = HOST, port: int = PORT):
    print(f"[Client] מתחבר לשרת {host}:{port} דרך MySocket (Windows API)...")
    sock = MySocket()

    try:
        sock.connect(host, port)
        # קבלת הודעת הפתיחה מהשרת
        cmd, welcome = Protocol.recv_message(sock)
        print(f"[Client] התקבלה הודעת פתיחה [{cmd}]: {welcome}\n")

        print("פקודות זמינות:")
        print("  1. ping       - בדיקת תקינות וזמן תגובה")
        print("  2. echo <msg> - שליחת הודעה שהשרת יחזיר")
        print("  3. status     - קבלת סטטוס מערכת Aura Drive")
        print("  4. exit       - התנתקות ויציאה\n")

        while True:
            try:
                user_input = input("AuraDrive> ").strip()
            except (EOFError, KeyboardInterrupt):
                break

            if not user_input:
                continue

            parts = user_input.split(" ", 1)
            cmd = parts[0].lower()
            arg = parts[1] if len(parts) > 1 else ""

            if cmd == "exit" or cmd == "quit":
                Protocol.send_message(sock, "DISCONNECT")
                break
            elif cmd == "ping":
                Protocol.send_message(sock, "PING")
                r_cmd, r_data = Protocol.recv_message(sock)
                print(f"<- [{r_cmd}]: {r_data}")
            elif cmd == "echo":
                msg = arg if arg else "Hello from Aura Drive Client!"
                Protocol.send_message(sock, "ECHO", msg)
                r_cmd, r_data = Protocol.recv_message(sock)
                print(f"<- [{r_cmd}]: {r_data}")
            elif cmd == "status":
                Protocol.send_message(sock, "STATUS")
                r_cmd, r_data = Protocol.recv_message(sock)
                print(f"<- [{r_cmd}]: {r_data}")
            else:
                Protocol.send_message(sock, cmd.upper(), arg)
                r_cmd, r_data = Protocol.recv_message(sock)
                print(f"<- [{r_cmd}]: {r_data}")

    except Exception as e:
        print(f"[Client] שגיאה: {e}")
    finally:
        sock.close()
        print("[Client] החיבור נסגר.")


if __name__ == "__main__":
    target_port = int(sys.argv[1]) if len(sys.argv) > 1 else PORT
    run_client(PORT=target_port)
