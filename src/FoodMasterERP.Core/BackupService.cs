namespace FoodMasterERP.Core;

public sealed class BackupService
{
    private readonly Db db;
    private readonly MasterData md;

    public BackupService(Db db, MasterData md) { this.db = db; this.md = md; }

    public string DefaultBackupFolder
    {
        get
        {
            var settings = md.Settings();
            var folder = string.IsNullOrWhiteSpace(settings.BackupPath) ? Path.Combine(db.RootDir, "Backups") : settings.BackupPath;
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public string CreateBackup(string? folder = null)
    {
        folder ??= DefaultBackupFolder;
        Directory.CreateDirectory(folder);
        var name = $"foodmaster-{DateTime.Now:yyyyMMdd-HHmmss}.db";
        var path = Path.Combine(folder, name);
        var size = db.BackupTo(path);
        using var c = db.Open();
        c.Cmd("INSERT INTO AppBackups(BackupDate,FilePath,FileSize,Status,Notes) VALUES($d,$p,$s,'OK','نسخة يدوية')")
            .P("$d", Db.Now()).P("$p", path).P("$s", size).X();
        md.Audit("Backup", 0, "Backup", $"{{\"Path\":\"{name}\",\"Size\":{size}}}");
        return path;
    }

    public List<(long Id, string Date, string Path, long Size, string Status)> List()
    {
        using var c = db.Open();
        using var q = c.Cmd("SELECT Id,BackupDate,FilePath,FileSize,Status FROM AppBackups ORDER BY Id DESC LIMIT 200");
        using var r = q.ExecuteReader();
        var list = new List<(long, string, string, long, string)>();
        while (r.Read()) list.Add((r.L(0), r.S(1), r.S(2), r.L(3), r.S(4)));
        return list;
    }

    public void Restore(string backupFile)
    {
        if (!File.Exists(backupFile)) throw new AppException("ملف النسخة الاحتياطية غير موجود.");
        var safety = Path.Combine(DefaultBackupFolder, $"before-restore-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        File.Copy(db.DbPath, safety, true);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Copy(backupFile, db.DbPath, true);
        db.Initialize();
        md.Audit("Restore", 0, "Restore", $"{{\"From\":\"{Path.GetFileName(backupFile)}\",\"Safety\":\"{Path.GetFileName(safety)}\"}}");
    }
}
