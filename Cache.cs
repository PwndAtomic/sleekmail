using System.Globalization;
using System.IO;
using System.Windows.Media;
using Microsoft.Data.Sqlite;

namespace SleekMail;

public class CachedMessage
{
    public string AccountId { get; set; } = "";
    public string Folder { get; set; } = "";
    public uint Uid { get; set; }
    public string Sender { get; set; } = "";
    public string SenderEmail { get; set; } = "";
    public string Subject { get; set; } = "";
    public long DateTicks { get; set; }
    public string Preview { get; set; } = "";
    public bool Unread { get; set; }
    public bool Flagged { get; set; }
    public bool HasAttachment { get; set; }

    public DateTime DateLocal => new DateTime(DateTicks, DateTimeKind.Utc).ToLocalTime();
    public string DateDisplay
    {
        get
        {
            var d = DateLocal;
            var today = DateTime.Today;
            if (d.Date == today) return d.ToString("HH:mm");
            if (d.Date == today.AddDays(-1)) return Loc.T("gisteren");
            if ((today - d.Date).TotalDays < 7) return d.ToString("ddd", CultureInfo.CurrentCulture);
            return d.ToString("dd/MM/yy");
        }
    }
    public string DateGroup
    {
        get
        {
            var d = DateLocal.Date;
            var today = DateTime.Today;
            if (d >= today) return Loc.T("Vandaag");
            if (d == today.AddDays(-1)) return Loc.T("Gisteren");
            double days = (today - d).TotalDays;
            if (days < 7) return Loc.T("Deze week");
            if (days < 14) return Loc.T("Vorige week");
            if (d.Year == today.Year && d.Month == today.Month) return Loc.T("Eerder deze maand");
            if (d.Year == today.Year)
            {
                var m = d.ToString("MMMM", CultureInfo.CurrentCulture);
                return m.Length > 0 ? char.ToUpper(m[0]) + m.Substring(1) : m;
            }
            return d.Year.ToString();
        }
    }
    public string PreviewClean
    {
        get
        {
            var p = Preview ?? "";
            if (p.IndexOf('<') >= 0)
            {
                p = System.Text.RegularExpressions.Regex.Replace(p, @"<(style|script)[^>]*>.*?</\1>|<!--.*?-->|<[^>]+>|<[^>]*$", " ", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                p = System.Net.WebUtility.HtmlDecode(p);
            }
            p = System.Text.RegularExpressions.Regex.Replace(p, @"\s+", " ").Trim();
            return p.Length > 220 ? p.Substring(0, 220) : p;
        }
    }
    public string Initial => string.IsNullOrWhiteSpace(Sender) ? "?" : char.ToUpperInvariant(Sender.Trim()[0]).ToString();
    public Brush AvatarBrush => UI.AvatarBrushFor(string.IsNullOrEmpty(SenderEmail) ? Sender : SenderEmail);
    public string MsgId() => AccountId + "|" + Folder + "|" + Uid;
}

public static class Cache
{
    private static string DbPath => Path.Combine(App.DataDir, "cache.db");
    private static readonly object Gate = new();
    private static readonly object ReadGate = new();

    private static SqliteConnection Open()
    {
        var con = new SqliteConnection("Data Source=" + DbPath);
        con.Open();
        using var pragma = con.CreateCommand();
        pragma.CommandText = "PRAGMA synchronous=NORMAL; PRAGMA temp_store=MEMORY; PRAGMA busy_timeout=5000;";
        pragma.ExecuteNonQuery();
        return con;
    }

    public static void Init()
    {
        Directory.CreateDirectory(App.DataDir);
        lock (Gate)
        {
            using var con = Open();
            DropIncompatibleTables(con);
            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
PRAGMA journal_mode=WAL;
CREATE TABLE IF NOT EXISTS folders (account_id TEXT NOT NULL, folder TEXT NOT NULL, uidvalidity INTEGER NOT NULL, PRIMARY KEY (account_id, folder));
CREATE TABLE IF NOT EXISTS messages (
  account_id TEXT NOT NULL, folder TEXT NOT NULL, uid INTEGER NOT NULL,
  sender TEXT NOT NULL, sender_email TEXT NOT NULL, subject TEXT NOT NULL,
  date_ticks INTEGER NOT NULL, preview TEXT NOT NULL,
  unread INTEGER NOT NULL, flagged INTEGER NOT NULL, has_attachment INTEGER NOT NULL,
  PRIMARY KEY (account_id, folder, uid));
CREATE INDEX IF NOT EXISTS idx_msg_date ON messages(account_id, folder, date_ticks DESC);
CREATE INDEX IF NOT EXISTS idx_msg_unread ON messages(unread);
CREATE TABLE IF NOT EXISTS bodies (account_id TEXT NOT NULL, folder TEXT NOT NULL, uid INTEGER NOT NULL, raw BLOB NOT NULL, PRIMARY KEY (account_id, folder, uid));";
            cmd.ExecuteNonQuery();
        }
    }

    // A cache.db written by an older SleekMail version has the same table names but other columns: rebuild it (it is only a cache).
    private static void DropIncompatibleTables(SqliteConnection con)
    {
        foreach (var (table, column) in new[] { ("messages", "account_id"), ("folders", "uidvalidity"), ("bodies", "account_id") })
        {
            try
            {
                using var exists = con.CreateCommand();
                exists.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$t";
                exists.Parameters.AddWithValue("$t", table);
                if (Convert.ToInt32(exists.ExecuteScalar()) == 0) continue;
                using var has = con.CreateCommand();
                has.CommandText = "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name=$c";
                has.Parameters.AddWithValue("$c", column);
                if (Convert.ToInt32(has.ExecuteScalar()) > 0) continue;
                using var drop = con.CreateCommand();
                drop.CommandText = "DROP TABLE IF EXISTS " + table + ";";
                drop.ExecuteNonQuery();
                App.LogCrash("Cache", new InvalidOperationException("Oude cache-tabel '" + table + "' vervangen."));
            }
            catch (Exception ex) { App.LogCrash("Cache.DropIncompatible", ex); }
        }
    }

    public static void EnsureUidValidity(string accountId, string folder, uint uidValidity)
    {
        lock (Gate)
        {
            using var con = Open();
            using var sel = con.CreateCommand();
            sel.CommandText = "SELECT uidvalidity FROM folders WHERE account_id=$a AND folder=$f";
            sel.Parameters.AddWithValue("$a", accountId);
            sel.Parameters.AddWithValue("$f", folder);
            var existing = sel.ExecuteScalar();
            if (existing != null && Convert.ToInt64(existing) != uidValidity)
            {
                using var del = con.CreateCommand();
                del.CommandText = "DELETE FROM messages WHERE account_id=$a AND folder=$f; DELETE FROM bodies WHERE account_id=$a AND folder=$f;";
                del.Parameters.AddWithValue("$a", accountId);
                del.Parameters.AddWithValue("$f", folder);
                del.ExecuteNonQuery();
            }
            using var up = con.CreateCommand();
            up.CommandText = "INSERT OR REPLACE INTO folders(account_id, folder, uidvalidity) VALUES ($a,$f,$v)";
            up.Parameters.AddWithValue("$a", accountId);
            up.Parameters.AddWithValue("$f", folder);
            up.Parameters.AddWithValue("$v", (long)uidValidity);
            up.ExecuteNonQuery();
        }
    }

    public static HashSet<uint> GetUids(string accountId, string folder)
    {
        var set = new HashSet<uint>();
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT uid FROM messages WHERE account_id=$a AND folder=$f";
            cmd.Parameters.AddWithValue("$a", accountId);
            cmd.Parameters.AddWithValue("$f", folder);
            using var r = cmd.ExecuteReader();
            while (r.Read()) set.Add((uint)r.GetInt64(0));
        }
        return set;
    }

    public static void DeleteUids(string accountId, string folder, IEnumerable<uint> uids)
    {
        var list = uids.ToList();
        if (list.Count == 0) return;
        lock (Gate)
        {
            using var con = Open();
            using var tx = con.BeginTransaction();
            using var cmd = con.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM messages WHERE account_id=$a AND folder=$f AND uid=$u; DELETE FROM bodies WHERE account_id=$a AND folder=$f AND uid=$u;";
            var pa = cmd.Parameters.Add("$a", SqliteType.Text);
            var pf = cmd.Parameters.Add("$f", SqliteType.Text);
            var pu = cmd.Parameters.Add("$u", SqliteType.Integer);
            pa.Value = accountId;
            pf.Value = folder;
            foreach (var u in list) { pu.Value = (long)u; cmd.ExecuteNonQuery(); }
            tx.Commit();
        }
    }

    public static void ClearFolder(string accountId, string folder)
    {
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "DELETE FROM messages WHERE account_id=$a AND (folder=$f OR folder LIKE $p); DELETE FROM bodies WHERE account_id=$a AND (folder=$f OR folder LIKE $p); DELETE FROM folders WHERE account_id=$a AND (folder=$f OR folder LIKE $p);";
            cmd.Parameters.AddWithValue("$a", accountId);
            cmd.Parameters.AddWithValue("$f", folder);
            cmd.Parameters.AddWithValue("$p", folder + "/%");
            cmd.ExecuteNonQuery();
        }
    }

    public static void UpsertMessages(IEnumerable<CachedMessage> msgs)
    {
        lock (Gate)
        {
            using var con = Open();
            using var tx = con.BeginTransaction();
            using var cmd = con.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"INSERT OR REPLACE INTO messages (account_id, folder, uid, sender, sender_email, subject, date_ticks, preview, unread, flagged, has_attachment)
VALUES ($a,$f,$u,$s,$se,$sub,$d,$p,$un,$fl,$att)";
            var pa = cmd.Parameters.Add("$a", SqliteType.Text);
            var pf = cmd.Parameters.Add("$f", SqliteType.Text);
            var pu = cmd.Parameters.Add("$u", SqliteType.Integer);
            var ps = cmd.Parameters.Add("$s", SqliteType.Text);
            var pse = cmd.Parameters.Add("$se", SqliteType.Text);
            var psub = cmd.Parameters.Add("$sub", SqliteType.Text);
            var pd = cmd.Parameters.Add("$d", SqliteType.Integer);
            var pp = cmd.Parameters.Add("$p", SqliteType.Text);
            var pun = cmd.Parameters.Add("$un", SqliteType.Integer);
            var pfl = cmd.Parameters.Add("$fl", SqliteType.Integer);
            var patt = cmd.Parameters.Add("$att", SqliteType.Integer);
            foreach (var m in msgs)
            {
                pa.Value = m.AccountId; pf.Value = m.Folder; pu.Value = (long)m.Uid;
                ps.Value = m.Sender; pse.Value = m.SenderEmail; psub.Value = m.Subject;
                pd.Value = m.DateTicks; pp.Value = m.Preview;
                pun.Value = m.Unread ? 1 : 0; pfl.Value = m.Flagged ? 1 : 0; patt.Value = m.HasAttachment ? 1 : 0;
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public static bool UpdateFlags(string accountId, string folder, uint uid, bool unread, bool flagged)
    {
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "UPDATE messages SET unread=$un, flagged=$fl WHERE account_id=$a AND folder=$f AND uid=$u AND (unread<>$un OR flagged<>$fl)";
            cmd.Parameters.AddWithValue("$un", unread ? 1 : 0);
            cmd.Parameters.AddWithValue("$fl", flagged ? 1 : 0);
            cmd.Parameters.AddWithValue("$a", accountId);
            cmd.Parameters.AddWithValue("$f", folder);
            cmd.Parameters.AddWithValue("$u", (long)uid);
            return cmd.ExecuteNonQuery() > 0;
        }
    }

    public static void MarkAllRead(string accountId, string folder)
    {
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "UPDATE messages SET unread=0 WHERE account_id=$a AND folder=$f";
            cmd.Parameters.AddWithValue("$a", accountId);
            cmd.Parameters.AddWithValue("$f", folder);
            cmd.ExecuteNonQuery();
        }
    }

    private const string Cols = "account_id, folder, uid, sender, sender_email, subject, date_ticks, preview, unread, flagged, has_attachment";

    public static List<CachedMessage> GetMessages(string accountId, string folder, int limit)
    {
        var list = new List<CachedMessage>();
        lock (ReadGate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT " + Cols + " FROM messages WHERE account_id=$a AND folder=$f ORDER BY date_ticks DESC LIMIT $lim";
            cmd.Parameters.AddWithValue("$a", accountId);
            cmd.Parameters.AddWithValue("$f", folder);
            cmd.Parameters.AddWithValue("$lim", limit);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(ReadMsg(r));
        }
        return list;
    }

    public static List<CachedMessage> GetSmart(string smartType, string? accountFilter, int limit)
    {
        var list = new List<CachedMessage>();
        lock (ReadGate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            string where = smartType switch
            {
                "SMART_INBOX" => "UPPER(folder)='INBOX'",
                "SMART_UNREAD" => "unread=1",
                "SMART_FLAGGED" => "flagged=1",
                _ => "1=1"
            };
            if (!string.IsNullOrEmpty(accountFilter))
            {
                where += " AND account_id=$a";
                cmd.Parameters.AddWithValue("$a", accountFilter);
            }
            cmd.CommandText = "SELECT " + Cols + " FROM messages WHERE " + where + " ORDER BY date_ticks DESC LIMIT $lim";
            cmd.Parameters.AddWithValue("$lim", limit);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(ReadMsg(r));
        }
        return list;
    }

    public static List<CachedMessage> Search(string text, int limit, string? accountId = null)
    {
        var list = new List<CachedMessage>();
        lock (ReadGate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT " + Cols + " FROM messages WHERE ($a IS NULL OR account_id=$a) AND (instr(lower(sender),lower($q))>0 OR instr(lower(sender_email),lower($q))>0 OR instr(lower(subject),lower($q))>0 OR instr(lower(preview),lower($q))>0) ORDER BY date_ticks DESC LIMIT $lim";
            cmd.Parameters.AddWithValue("$q", text);
            cmd.Parameters.AddWithValue("$a", (object?)accountId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$lim", limit);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(ReadMsg(r));
        }
        return list;
    }

    public static Dictionary<(string, string), int> GetUnreadMap()
    {
        var map = new Dictionary<(string, string), int>();
        lock (ReadGate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT account_id, folder, COUNT(*) FROM messages WHERE unread=1 GROUP BY account_id, folder";
            using var r = cmd.ExecuteReader();
            while (r.Read()) map[(r.GetString(0), r.GetString(1))] = r.GetInt32(2);
        }
        return map;
    }

    public static int CountSmart(string smartType, string? accountFilter)
    {
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            string where = smartType switch
            {
                "SMART_INBOX" => "UPPER(folder)='INBOX' AND unread=1",
                "SMART_UNREAD" => "unread=1",
                "SMART_FLAGGED" => "flagged=1 AND unread=1",
                _ => "unread=1"
            };
            if (!string.IsNullOrEmpty(accountFilter))
            {
                where += " AND account_id=$a";
                cmd.Parameters.AddWithValue("$a", accountFilter);
            }
            cmd.CommandText = "SELECT COUNT(*) FROM messages WHERE " + where;
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
    }

    public static int GetUnreadCount(string? accountId = null, string? folder = null)
    {
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            var conds = new List<string> { "unread=1" };
            if (!string.IsNullOrEmpty(accountId)) { conds.Add("account_id=$a"); cmd.Parameters.AddWithValue("$a", accountId); }
            if (!string.IsNullOrEmpty(folder)) { conds.Add("folder=$f"); cmd.Parameters.AddWithValue("$f", folder); }
            cmd.CommandText = "SELECT COUNT(*) FROM messages WHERE " + string.Join(" AND ", conds);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
    }

    public static byte[]? GetBody(string accountId, string folder, uint uid)
    {
        lock (ReadGate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT raw FROM bodies WHERE account_id=$a AND folder=$f AND uid=$u";
            cmd.Parameters.AddWithValue("$a", accountId);
            cmd.Parameters.AddWithValue("$f", folder);
            cmd.Parameters.AddWithValue("$u", (long)uid);
            return cmd.ExecuteScalar() as byte[];
        }
    }

    public static void SaveBody(string accountId, string folder, uint uid, byte[] raw)
    {
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO bodies(account_id, folder, uid, raw) VALUES ($a,$f,$u,$r)";
            cmd.Parameters.AddWithValue("$a", accountId);
            cmd.Parameters.AddWithValue("$f", folder);
            cmd.Parameters.AddWithValue("$u", (long)uid);
            cmd.Parameters.AddWithValue("$r", raw);
            cmd.ExecuteNonQuery();
        }
    }

    public static void RemoveAccount(string accountId)
    {
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "DELETE FROM messages WHERE account_id=$a; DELETE FROM bodies WHERE account_id=$a; DELETE FROM folders WHERE account_id=$a;";
            cmd.Parameters.AddWithValue("$a", accountId);
            cmd.ExecuteNonQuery();
        }
    }

    public static long GetCacheSizeBytes()
    {
        long total = 0;
        foreach (var p in new[] { DbPath, DbPath + "-wal" })
            if (File.Exists(p)) total += new FileInfo(p).Length;
        return total;
    }

    public static void ClearAll()
    {
        lock (Gate)
        {
            using var con = Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "DELETE FROM bodies; DELETE FROM messages; DELETE FROM folders;";
            cmd.ExecuteNonQuery();
            using var vac = con.CreateCommand();
            vac.CommandText = "PRAGMA wal_checkpoint(TRUNCATE); VACUUM;";
            vac.ExecuteNonQuery();
        }
    }

    private static CachedMessage ReadMsg(SqliteDataReader r) => new()
    {
        AccountId = r.GetString(0),
        Folder = r.GetString(1),
        Uid = (uint)r.GetInt64(2),
        Sender = r.GetString(3),
        SenderEmail = r.GetString(4),
        Subject = r.GetString(5),
        DateTicks = r.GetInt64(6),
        Preview = r.GetString(7),
        Unread = r.GetInt32(8) == 1,
        Flagged = r.GetInt32(9) == 1,
        HasAttachment = r.GetInt32(10) == 1
    };
}

