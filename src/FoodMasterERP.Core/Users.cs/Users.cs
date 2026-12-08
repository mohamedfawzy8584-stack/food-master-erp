using System.Security.Cryptography;

namespace FoodMasterERP.Core;

/// <summary>أدوار المستخدمين وقواعد الصلاحيات. لا تعتمد على WPF حتى يستخدمها أي عميل آخر.</summary>
public static class Roles
{
    public const string Admin = "admin";
    public const string Manager = "manager";
    public const string Viewer = "viewer";

    public static readonly (string Key, string Name)[] All =
    {
        (Admin, "مدير النظام"),
        (Manager, "مدير عمليات"),
        (Viewer, "مطّلع (قراءة فقط)")
    };

    public static string Ar(string? role) => role switch
    {
        Admin => "مدير النظام",
        Manager => "مدير عمليات",
        Viewer => "مطّلع (قراءة فقط)",
        _ => role ?? ""
    };

    /// <summary>الدور الفاضي (يعني مفيش تسجيل دخول مفعّل) بيتعامل كمدير نظام.</summary>
    public static bool IsAdmin(string? role) => string.IsNullOrEmpty(role) || role == Admin;

    public static bool CanManageUsers(string? role) => IsAdmin(role);
    public static bool CanEditSettings(string? role) => IsAdmin(role);
    public static bool CanViewAudit(string? role) => IsAdmin(role);

    /// <summary>إنشاء وترحيل وإلغاء المستندات والحركات المالية.</summary>
    public static bool CanOperate(string? role) => string.IsNullOrEmpty(role) || role == Admin || role == Manager;
}

public sealed class UserRow
{
    public long Id { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Role { get; set; } = Roles.Admin;
    public bool IsActive { get; set; }
    public string CreatedAt { get; set; } = "";
    public string LastLoginAt { get; set; } = "";
    public bool HasPassword { get; set; }
    public string RoleName => Roles.Ar(Role);
    public string StatusText => IsActive ? "مفعّل" : "موقوف";
    public string PasswordText => HasPassword ? "مضبوطة" : "بدون كلمة مرور";
    public string LastLoginText => string.IsNullOrWhiteSpace(LastLoginAt) ? "-" : LastLoginAt;
}

/// <summary>
/// إدارة المستخدمين: إضافة، تعطيل، تغيير دور، كلمة مرور، وتسجيل الدخول.
/// كلمات المرور تُخزن كـ PBKDF2-SHA256 مع ملح عشوائي، ولا تُخزن كنص صريح أبداً.
/// </summary>
public sealed class Users
{
    private const int Iterations = 120_000;
    private const int MinPasswordLength = 6;
    public const string LoginEnabledKey = "auth.loginEnabled";

    private readonly Db db;

    public Users(Db db) { this.db = db; }

    public bool LoginEnabled
    {
        get => GetSetting(LoginEnabledKey) == "1";
        set => SetSetting(LoginEnabledKey, value ? "1" : "0");
    }

    public int Count()
    {
        using var c = db.Open();
        using var cmd = c.Cmd("SELECT COUNT(1) FROM Users");
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public List<UserRow> List()
    {
        using var c = db.Open();
        using var cmd = c.Cmd(
            "SELECT Id,Username,DisplayName,Role,IsActive,CreatedAt,LastLoginAt,PasswordHash FROM Users " +
            "ORDER BY CASE WHEN Role='admin' THEN 0 ELSE 1 END, Username");
        using var r = cmd.ExecuteReader();
        var list = new List<UserRow>();
        while (r.Read())
        {
            var role = r.IsDBNull(3) ? "" : r.GetString(3);
            list.Add(new UserRow
            {
                Id = r.GetInt64(0),
                Username = r.IsDBNull(1) ? "" : r.GetString(1),
                DisplayName = r.IsDBNull(2) ? "" : r.GetString(2),
                Role = string.IsNullOrWhiteSpace(role) ? Roles.Admin : role,
                IsActive = !r.IsDBNull(4) && r.GetInt64(4) != 0,
                CreatedAt = r.IsDBNull(5) ? "" : r.GetString(5),
                LastLoginAt = r.IsDBNull(6) ? "" : r.GetString(6),
                HasPassword = !r.IsDBNull(7) && r.GetString(7).Length > 0
            });
        }
        return list;
    }

    /// <summary>ينشئ حساب مدير النظام لو مفيش أي مستخدم (بدون كلمة مرور، كما في المواصفات).</summary>
    public UserRow EnsureAdmin()
    {
        var all = List();
        if (all.Count > 0) return all[0];
        return Create("admin", "مدير النظام", Roles.Admin, null);
    }

    public UserRow Create(string username, string displayName, string role, string? password)
    {
        username = (username ?? "").Trim();
        if (username.Length < 3) throw new AppException("اسم الدخول لازم يكون 3 حروف على الأقل.");
        if (username.Contains(' ')) throw new AppException("اسم الدخول لازم يكون بدون مسافات.");
        if (!Roles.All.Any(x => x.Key == role)) role = Roles.Admin;
        if (!string.IsNullOrEmpty(password)) ValidatePassword(password);

        using (var c = db.Open())
        {
            using (var chk = c.Cmd("SELECT COUNT(1) FROM Users WHERE lower(Username)=lower(@u)"))
            {
                chk.P("@u", username);
                if (Convert.ToInt64(chk.ExecuteScalar()) > 0) throw new AppException("اسم الدخول ده موجود بالفعل.");
            }
            using var cmd = c.Cmd(
                "INSERT INTO Users(Username,PasswordHash,DisplayName,IsActive,CreatedAt,Role,LastLoginAt) " +
                "VALUES(@u,@p,@d,1,@t,@r,'')");
            cmd.P("@u", username).P("@p", string.IsNullOrEmpty(password) ? "" : Hash(password))
               .P("@d", (displayName ?? "").Trim()).P("@t", Db.Now()).P("@r", role);
            cmd.ExecuteNonQuery();
        }
        return List().First(x => string.Equals(x.Username, username, StringComparison.OrdinalIgnoreCase));
    }

    public void Update(long id, string displayName, string role)
    {
        if (!Roles.All.Any(x => x.Key == role)) throw new AppException("الدور غير معروف.");
        var all = List();
        var user = all.FirstOrDefault(x => x.Id == id) ?? throw new AppException("المستخدم غير موجود.");
        if (user.Role == Roles.Admin && role != Roles.Admin && all.Count(x => x.Role == Roles.Admin && x.IsActive) <= 1)
            throw new AppException("لازم يفضل مدير نظام واحد مفعّل على الأقل.");
        using var c = db.Open();
        using var cmd = c.Cmd("UPDATE Users SET DisplayName=@d, Role=@r WHERE Id=@id");
        cmd.P("@d", (displayName ?? "").Trim()).P("@r", role).P("@id", id);
        cmd.ExecuteNonQuery();
    }

    public void SetActive(long id, bool active)
    {
        var all = List();
        var user = all.FirstOrDefault(x => x.Id == id) ?? throw new AppException("المستخدم غير موجود.");
        if (!active && user.Role == Roles.Admin && all.Count(x => x.Role == Roles.Admin && x.IsActive) <= 1)
            throw new AppException("لازم يفضل مدير نظام واحد مفعّل على الأقل.");
        using var c = db.Open();
        using var cmd = c.Cmd("UPDATE Users SET IsActive=@a WHERE Id=@id");
        cmd.P("@a", active ? 1 : 0).P("@id", id);
        cmd.ExecuteNonQuery();
    }

    public void SetPassword(long id, string password)
    {
        ValidatePassword(password);
        using var c = db.Open();
        using var cmd = c.Cmd("UPDATE Users SET PasswordHash=@p WHERE Id=@id");
        cmd.P("@p", Hash(password)).P("@id", id);
        cmd.ExecuteNonQuery();
    }

    public void ClearPassword(long id)
    {
        using var c = db.Open();
        using var cmd = c.Cmd("UPDATE Users SET PasswordHash='' WHERE Id=@id");
        cmd.P("@id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>يرجع المستخدم لو اسم الدخول وكلمة المرور صح والحساب مفعّل، وإلا null.</summary>
    public UserRow? Authenticate(string? username, string? password)
    {
        var all = List();
        var user = all.FirstOrDefault(x => string.Equals(x.Username, (username ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        if (user == null || !user.IsActive || !user.HasPassword) return null;
        var stored = StoredHash(user.Id);
        if (!Verify(password ?? "", stored)) return null;
        using (var c = db.Open())
        {
            using var cmd = c.Cmd("UPDATE Users SET LastLoginAt=@t WHERE Id=@id");
            cmd.P("@t", Db.Now()).P("@id", user.Id);
            cmd.ExecuteNonQuery();
        }
        user.LastLoginAt = Db.Now();
        return user;
    }

    /// <summary>هل يوجد مستخدم مفعّل بكلمة مرور (يعني تسجيل الدخول ممكن فعلاً)؟</summary>
    public bool CanSignIn() => List().Any(x => x.IsActive && x.HasPassword);

    private string StoredHash(long id)
    {
        using var c = db.Open();
        using var cmd = c.Cmd("SELECT PasswordHash FROM Users WHERE Id=@id");
        cmd.P("@id", id);
        return (cmd.ExecuteScalar() as string) ?? "";
    }

    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Trim().Length < MinPasswordLength)
            throw new AppException("كلمة المرور لازم تكون " + MinPasswordLength + " حروف على الأقل.");
    }

    private static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return "PBKDF2$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(key);
    }

    private static bool Verify(string password, string stored)
    {
        try
        {
            var parts = (stored ?? "").Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2") return false;
            var iterations = int.Parse(parts[1]);
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch { return false; }
    }

    private string GetSetting(string key)
    {
        using var c = db.Open();
        using var cmd = c.Cmd("SELECT Value FROM AppSettings WHERE Key=@k");
        cmd.P("@k", key);
        return (cmd.ExecuteScalar() as string) ?? "";
    }

    private void SetSetting(string key, string value)
    {
        using var c = db.Open();
        using var cmd = c.Cmd("INSERT INTO AppSettings(Key,Value) VALUES(@k,@v) ON CONFLICT(Key) DO UPDATE SET Value=@v");
        cmd.P("@k", key).P("@v", value);
        cmd.ExecuteNonQuery();
    }
}
