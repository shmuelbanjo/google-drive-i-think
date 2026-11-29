"""
============================================================
  socket_client.py - תוכנת לקוח Socket עבור Aura Drive
  ----------------------------------------------------------
  מבנה השכבות:
  Client -> Protocol -> My Socket -> Windows API -> TCP
============================================================
"""

import sys
import os

# הוספת תיקיית הלקוח ל-PATH
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from sockets.socket_client import AuraSocketClient


def main():
    host = "127.0.0.1"
    port = 5050
    print("==================================================")
    print(" Aura Drive - לקוח Socket עצמאי (Windows API)")
    print(f" מתחבר לשרת: {host}:{port}")
    print("==================================================")

    client = AuraSocketClient(host, port)
    try:
        cmd, welcome = client.connect()
        print(f"[OK] מחובר בהצלחה! הודעת שרת: {welcome}\n")

        print("פקודות זמינות:")
        print("  1. ping        - בדיקת Latency וזמן תגובה")
        print("  2. echo <msg>  - שליחת הודעה ובדיקת מענה")
        print("  3. status      - בדיקת מצב שרת ה-TCP")
        print("  4. exit        - התנתקות ויציאה\n")

        while True:
            try:
                line = input("AuraClient> ").strip()
            except (EOFError, KeyboardInterrupt):
                break

            if not line:
                continue

            parts = line.split(" ", 1)
            action = parts[0].lower()
            arg = parts[1] if len(parts) > 1 else ""

            if action in ("exit", "quit"):
                client.disconnect()
                break
            elif action == "ping":
                ms = client.ping()
                print(f"<- [PONG] זמן תגובה: {ms:.2f} ms")
            elif action == "echo":
                msg = arg if arg else "Hello from Aura Client!"
                reply = client.echo(msg)
                print(f"<- [ECHO_REPLY]: {reply}")
            elif action == "status":
                status = client.status()
                print(f"<- [STATUS]: {status}")
            else:
                print("פקודה לא מוכרת. נסה: ping, echo <msg>, status, exit")

    except Exception as e:
        print(f"[שגיאה]: {e}")
    finally:
        client.disconnect()
        print("החיבור נסגר.")


if __name__ == "__main__":
    main()
