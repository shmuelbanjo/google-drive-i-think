using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Server.Data;

namespace Server.Endpoints;

public static class FileEndpoints
{
    private const long MaxFileSize = 100L * 1024 * 1024;

    public static void MapFileEndpoints(this WebApplication app, string storageRoot)
    {
        Directory.CreateDirectory(storageRoot);
        var files = app.MapGroup("/api/files").RequireAuthorization();
        var folders = app.MapGroup("/api/folders").RequireAuthorization();

        static Guid? UserId(ClaimsPrincipal principal) =>
            Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

        static bool OwnsPath(string storageKey, Guid userId)
        {
            var ownerFolder = storageKey.Replace('\\', '/').Split('/').FirstOrDefault();
            return Guid.TryParse(ownerFolder, out var owner) && owner == userId;
        }

        static string SafePath(string root, Guid userId, string storageKey)
        {
            var userRoot = Path.GetFullPath(Path.Combine(root, userId.ToString()));
            var full = Path.GetFullPath(Path.Combine(root, storageKey.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(userRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException();
            return full;
        }

        // ------------------העלאה--------------------
        // 1. בודק שהמשתמש מחובר, שנבחר קובץ ושהוא לא גדול מ-100MB.
        // 2. נותן לקובץ שם חדש ואקראי (מזהה + הסיומת המקורית), כדי שלא יהיו התנגשויות בין קבצים.
        // 3. בונה נתיב בתוך התיקייה של המשתמש: storage/{מזהה המשתמש}/{השם החדש}, ובודק שהנתיב לא יוצא ממנה.
        // 4. כותב את הקובץ לדיסק, ואז שומר במסד רשומה עם השם המקורי, הגודל, הסוג והנתיב.
        files.MapPost("/", async (IFormFile? file, string? folderId, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            if (file is null || file.Length == 0) return Results.BadRequest(new { message = "לא נבחר קובץ" });
            if (file.Length > MaxFileSize) return Results.Json(new { message = "הקובץ גדול מדי (מקסימום 100MB)" }, statusCode: 413);
            Guid? parent = Guid.TryParse(folderId, out var parsedFolder) ? parsedFolder : null;
            if (parent is not null && !await db.Folders.AnyAsync(f => f.Id == parent && f.OwnerId == userId))
                return Results.BadRequest(new { message = "התיקייה אינה קיימת" });

            var fileId = Guid.NewGuid();
            var extension = Path.GetExtension(file.FileName);
            if (extension.Length > 20 || extension.Any(Path.GetInvalidFileNameChars().Contains)) extension = "";
            var storageKey = $"{userId}/{fileId}{extension}";
            var fullPath = SafePath(storageRoot, userId.Value, storageKey);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            await using (var stream = File.Create(fullPath)) await file.CopyToAsync(stream);

            var record = new StoredFile { Id = fileId, OwnerId = userId.Value, FolderId = parent, Name = Path.GetFileName(file.FileName), ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType, Size = file.Length, StorageKey = storageKey };
            db.Files.Add(record);
            await db.SaveChangesAsync();
            return Results.Ok(ToDto(record));
        }).DisableAntiforgery();

        // ------------------רשימת קבצים--------------------
        // מחזיר רק את הקבצים של המשתמש המחובר.
        // לפי הבקשה אפשר לסנן: קבצים באשפה או לא, מסומנים בכוכב, תיקייה מסוימת או חיפוש לפי שם.
        // בסוף ממיין לפי תאריך, שם או גודל. רק המסד נבדק כאן, בלי לגעת בקבצים בדיסק.
        files.MapGet("/", async (string? search, string? sort, string? folderId, bool? starred, bool? trash, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var query = db.Files.Where(f => f.OwnerId == userId.Value).AsQueryable();
            query = trash == true ? query.Where(f => f.DeletedAt != null) : query.Where(f => f.DeletedAt == null);
            if (starred == true) query = query.Where(f => f.IsStarred);
            if (Guid.TryParse(folderId, out var folder)) query = query.Where(f => f.FolderId == folder);
            if (!string.IsNullOrWhiteSpace(search)) query = query.Where(f => f.Name.ToLower().Contains(search.ToLower()));
            query = sort?.ToLowerInvariant() switch { "name" => query.OrderBy(f => f.Name), "size" => query.OrderByDescending(f => f.Size), "oldest" => query.OrderBy(f => f.CreatedAt), _ => query.OrderByDescending(f => f.CreatedAt) };
            return Results.Ok(await query.Select(ToDtoExpression).ToListAsync());
        });

        // ------------------שינוי שם כוכב העברה לתיקייה--------------------
        // מוצא את הקובץ במסד, ורק אם הוא שייך למשתמש ולא נמצא באשפה.
        // משנה רק את מה שנשלח: שם חדש, סימון בכוכב או תיקייה חדשה (מחרוזת ריקה = התיקייה הראשית).
        // לפני העברה לתיקייה בודק שהיא קיימת ושייכת למשתמש. כל השינויים הם במסד בלבד: הקובץ בדיסק לא זז.
        files.MapPatch("/{id:guid}", async (Guid id, UpdateFileRequest input, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var record = await db.Files.FirstOrDefaultAsync(f => f.Id == id && f.OwnerId == userId && f.DeletedAt == null);
            if (record is null) return Results.NotFound(new { message = "הקובץ לא נמצא" });
            if (!string.IsNullOrWhiteSpace(input.Name)) record.Name = Path.GetFileName(input.Name.Trim());
            if (input.Starred is not null) record.IsStarred = input.Starred.Value;
            // העברה לתיקייה: מחרוזת ריקה = התיקייה הראשית
            if (input.FolderId is not null)
            {
                if (input.FolderId == "") record.FolderId = null;
                else if (Guid.TryParse(input.FolderId, out var target) && await db.Folders.AnyAsync(f => f.Id == target && f.OwnerId == userId))
                    record.FolderId = target;
                else return Results.BadRequest(new { message = "התיקייה אינה קיימת" });
            }
            await db.SaveChangesAsync();
            return Results.Ok(ToDto(record));
        });

        // ------------------הורדה ותצוגה מקדימה--------------------
        // מוצא את הקובץ במסד ובודק שהוא של המשתמש, שהוא לא באשפה ושהנתיב שלו בתוך התיקייה של המשתמש.
        // בתצוגה מקדימה הקובץ מוצג בדפדפן, עם הגנות שמונעות מקובץ (למשל SVG) להריץ קוד.
        // בהורדה רגילה נשמר זמן הגישה האחרון, והקובץ נקרא מהדיסק ונשלח בחתיכות, בשמו המקורי.
        files.MapGet("/{id:guid}", async (Guid id, bool? inline, HttpContext http, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var record = await db.Files.FirstOrDefaultAsync(f => f.Id == id && f.OwnerId == userId && f.DeletedAt == null);
            if (record is null || !OwnsPath(record.StorageKey, userId.Value)) return Results.Forbid();
            string fullPath;
            try { fullPath = SafePath(storageRoot, userId.Value, record.StorageKey); } catch { return Results.Forbid(); }
            if (!File.Exists(fullPath)) return Results.NotFound(new { message = "הקובץ חסר מהאחסון" });

            // תצוגה מקדימה: הקובץ מוגש לתצוגה בדפדפן ולא להורדה
            if (inline == true)
            {
                var previewType = PreviewContentType(record);
                if (previewType is null) return Results.Json(new { message = "אין תצוגה מקדימה לסוג הקובץ הזה" }, statusCode: 415);
                var headers = http.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["Content-Disposition"] = "inline; filename*=UTF-8''" + Uri.EscapeDataString(record.Name);
                // קובץ שהמשתמש העלה לא יכול להריץ סקריפטים בכתובת של השרת (למשל SVG עם JavaScript).
                // PDF לא מקבל sandbox כי מציג ה-PDF של הדפדפן לא עובד בתוכו
                if (previewType != "application/pdf")
                    headers["Content-Security-Policy"] = "sandbox; default-src 'none'; img-src 'self' data:; media-src 'self'; style-src 'unsafe-inline'";
                return Results.File(fullPath, previewType, enableRangeProcessing: true);
            }

            record.LastAccessedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.File(fullPath, record.ContentType, record.Name);
        });

        // ------------------מחיקה לאשפה--------------------
        // הקובץ לא נמחק באמת: במסד רק נרשם תאריך המחיקה (DeletedAt).
        // מעכשיו הוא מופיע רק באשפה. הקובץ בדיסק נשאר במקומו, ולכן אפשר לשחזר אותו.
        files.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var record = await db.Files.FirstOrDefaultAsync(f => f.Id == id && f.OwnerId == userId && f.DeletedAt == null);
            if (record is null) return Results.NotFound(new { message = "הקובץ לא נמצא" });
            record.DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "הקובץ הועבר לאשפה" });
        });

        // ------------------שחזור מהאשפה--------------------
        // מוצא קובץ שנמצא באשפה ומוחק את תאריך המחיקה שלו.
        // הקובץ חוזר לרשימה הרגילה, במקום שבו היה. בדיסק לא משתנה כלום.
        files.MapPost("/{id:guid}/restore", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var record = await db.Files.FirstOrDefaultAsync(f => f.Id == id && f.OwnerId == userId && f.DeletedAt != null);
            if (record is null) return Results.NotFound(new { message = "הקובץ לא נמצא באשפה" });
            record.DeletedAt = null;
            await db.SaveChangesAsync();
            return Results.Ok(ToDto(record));
        });

        // ------------------מחיקה לצמיתות--------------------
        // אפשר למחוק לצמיתות רק קובץ שכבר נמצא באשפה.
        // 1. בודק שהקובץ שייך למשתמש ומוחק אותו מהדיסק.
        // 2. מוחק את הרשומה שלו מהמסד.
        // מכאן אין דרך לשחזר את הקובץ.
        files.MapDelete("/{id:guid}/permanent", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var record = await db.Files.FirstOrDefaultAsync(f => f.Id == id && f.OwnerId == userId && f.DeletedAt != null);
            if (record is null) return Results.NotFound(new { message = "הקובץ לא נמצא באשפה" });
            try { if (OwnsPath(record.StorageKey, userId.Value)) File.Delete(SafePath(storageRoot, userId.Value, record.StorageKey)); } catch { }
            db.Files.Remove(record);
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "הקובץ נמחק לצמיתות" });
        });

        // ------------------רשימת תיקיות--------------------
        // מחזיר את כל התיקיות של המשתמש המחובר, ממוינות לפי שם.
        // התיקיות קיימות רק במסד: בדיסק אין תיקייה בשם "עבודה" או "תמונות".
        folders.MapGet("/", async (ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            return Results.Ok(await db.Folders.Where(f => f.OwnerId == userId).OrderBy(f => f.Name).ToListAsync());
        });

        // ------------------יצירת תיקייה--------------------
        // בודק שיש שם לתיקייה, ואם היא בתוך תיקייה אחרת, שתיקיית האב קיימת ושייכת למשתמש.
        // שומר את התיקייה במסד. אם כבר יש תיקייה בשם הזה, מוחזרת שגיאה.
        folders.MapPost("/", async (CreateFolderRequest input, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var name = Path.GetFileName(input.Name?.Trim() ?? "");
            if (string.IsNullOrWhiteSpace(name)) return Results.BadRequest(new { message = "שם תיקייה חסר" });
            if (input.ParentId is not null && !await db.Folders.AnyAsync(f => f.Id == input.ParentId && f.OwnerId == userId)) return Results.BadRequest(new { message = "תיקיית האב אינה קיימת" });
            var folder = new Folder { OwnerId = userId.Value, ParentId = input.ParentId, Name = name };
            db.Folders.Add(folder);
            try { await db.SaveChangesAsync(); } catch (DbUpdateException) { return Results.Conflict(new { message = "תיקייה בשם הזה כבר קיימת" }); }
            return Results.Ok(folder);
        });

        // ------------------שינוי שם תיקייה--------------------
        // מוצא את התיקייה ובודק שהיא של המשתמש, ואז משנה את השם שלה במסד.
        folders.MapPatch("/{id:guid}", async (Guid id, CreateFolderRequest input, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var folder = await db.Folders.FirstOrDefaultAsync(f => f.Id == id && f.OwnerId == userId);
            if (folder is null) return Results.NotFound(new { message = "התיקייה לא נמצאה" });
            folder.Name = Path.GetFileName(input.Name?.Trim() ?? folder.Name);
            await db.SaveChangesAsync();
            return Results.Ok(folder);
        });

        // ------------------מחיקת תיקייה--------------------
        // מותר למחוק רק תיקייה ריקה: בלי תיקיות פנימיות ובלי קבצים פעילים.
        // אם היא ריקה, היא נמחקת מהמסד. בדיסק אין מה למחוק, כי התיקיות קיימות רק במסד.
        folders.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
        {
            var userId = UserId(principal);
            if (userId is null) return Results.Unauthorized();
            var folder = await db.Folders.FirstOrDefaultAsync(f => f.Id == id && f.OwnerId == userId);
            if (folder is null) return Results.NotFound(new { message = "התיקייה לא נמצאה" });
            if (await db.Folders.AnyAsync(f => f.ParentId == id && f.OwnerId == userId) || await db.Files.AnyAsync(f => f.FolderId == id && f.OwnerId == userId && f.DeletedAt == null)) return Results.Conflict(new { message = "אי אפשר למחוק תיקייה שאינה ריקה" });
            db.Folders.Remove(folder);
            await db.SaveChangesAsync();
            return Results.Ok(new { message = "התיקייה נמחקה" });
        });
    }

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".csv", ".json", ".xml", ".log", ".yml", ".yaml", ".ini", ".cfg", ".html", ".htm", ".css",
        ".js", ".ts", ".py", ".cs", ".java", ".c", ".cpp", ".h", ".sql", ".sh", ".bat", ".ps1"
    };

    // סוג התוכן שבו מוגשת התצוגה המקדימה, או null אם אין לקובץ תצוגה מקדימה.
    // קבצי טקסט (כולל HTML) מוגשים תמיד כטקסט רגיל, כדי שהדפדפן לא יריץ אותם
    private static string? PreviewContentType(StoredFile f)
    {
        var type = f.ContentType.ToLowerInvariant();
        var ext = Path.GetExtension(f.Name);
        if (type.StartsWith("image/") || type.StartsWith("video/") || type.StartsWith("audio/")) return type;
        if (type == "application/pdf" || ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase)) return "application/pdf";
        if (type.StartsWith("text/") || type == "application/json" || TextExtensions.Contains(ext)) return "text/plain; charset=utf-8";
        return null;
    }

    public record UpdateFileRequest(string? Name, bool? Starred, string? FolderId);
    public record CreateFolderRequest(string? Name, Guid? ParentId);
    private static object ToDto(StoredFile f) => new { id = f.Id, name = f.Name, size = f.Size, contentType = f.ContentType, createdAt = f.CreatedAt, starred = f.IsStarred, deletedAt = f.DeletedAt, folderId = f.FolderId };
    private static System.Linq.Expressions.Expression<Func<StoredFile, object>> ToDtoExpression => f => new { id = f.Id, name = f.Name, size = f.Size, contentType = f.ContentType, createdAt = f.CreatedAt, starred = f.IsStarred, deletedAt = f.DeletedAt, folderId = f.FolderId };
}
