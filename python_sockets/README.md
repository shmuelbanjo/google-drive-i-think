# שכבת התקשורת - My Socket + Windows API + TCP

מודול זה מממש את תשתית התקשורת של פרויקט **Aura Drive** בדיוק לפי המבנה שנבחר במסמך התכנון:

```text
Client
   ↓
Protocol
   ↓
My Socket
   ↓
Windows API
   ↓
TCP
   ↓
Network
   ↓
TCP
   ↓
Windows API
   ↓
My Socket
   ↓
Protocol
   ↓
Server
```

---

## מבנה המודול

1. **`windows_api.py` (שכבת Windows API):**
   - ביצוע קריאות מערכת ישירות לספריית `ws2_32.dll` של Windows (Winsock2) באמצעות `ctypes`.
   - ייבוא פונקציות המערכת: `WSAStartup`, `WSACleanup`, `socket`, `bind`, `listen`, `accept`, `connect`, `send`, `recv`, `closesocket`, `WSAGetLastError`, `htons`, `ntohs`, `inet_addr`.

2. **`my_socket.py` (שכבת My Socket):**
   - מחלקה עצמאית (`MySocket`) שאינה משתמשת בספריית `socket` המובנית של פייתון.
   - אחראית על ניהול מחזור חיי ה-Socket: יצירה, חיבור, האזנה, שליחה וקבלה, סגירה וטיפול בשגיאות מערכת.

3. **`protocol.py` (שכבת הפרוטוקול):**
   - אחראית על אריזה (Packing) ופריקה (Unpacking) של הודעות מעל TCP.
   - פותרת את בעיית ה-Framing של TCP (מניעת פיצול או איחוד הודעות ב-Stream) באמצעות Header באורך 4 בתים (Big-Endian) המציין את אורך ההודעה.

4. **`server.py`:**
   - שרת TCP עצמאי התומך בריבוי לקוחות במקביל (Multi-threading).
   - תומך בפקודות: `PING`, `ECHO`, `STATUS`, `DISCONNECT`.

5. **`client.py`:**
   - לקוח TCP עצמאי עם ממשק אינטראקטיבי לשליחה וקבלה של פקודות מול השרת.

---

## הפעלה

### הפעלת השרת:
```bash
python server.py
```

### הפעלת הלקוח:
```bash
python client.py
```

> **הערה חשובה:** הפרוטוקול זהה במדויק לפרוטוקול של שרת ה-C# (`AuraSocketServer`), כך שלקוח הפייתון יכול לתקשר גם ישירות עם שרת ה-C# הפועל על פורט 5050!
