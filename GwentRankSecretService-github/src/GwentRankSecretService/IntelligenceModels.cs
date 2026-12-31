using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GwentGameplay;

namespace GwentRankSecretService;

internal sealed class ServiceData
{
    public int SchemaVersion = 2;
    public string OwnerUserId = string.Empty;
    public bool ImportedOnce;
    public string UpdatedAtUtc = string.Empty;
    public List<string> ImportedGameIds = new();
    public List<OpponentRecord> Opponents = new();
    public List<string> NameLookupAttempted = new();
    [JsonIgnore]
    public List<LogEntry> Logs = new();

    public OpponentRecord? FindOpponent(string id)
    {
        for (int i = 0; i < Opponents.Count; i++)
        {
            if (Opponents[i].Id == id)
                return Opponents[i];
        }
        return null;
    }

    public void AddLog(string text)
    {
        string time = DateTimeOffset.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        Logs.Add(new LogEntry
        {
            Time = time,
            Text = text
        });
        SessionLogFile.Append(time, text);
        if (Logs.Count > 160)
            Logs.RemoveRange(0, Logs.Count - 160);
    }

    public ServiceData Clone()
    {
        string json = JsonSerializer.Serialize(this, StoreJson.Options);
        return JsonSerializer.Deserialize<ServiceData>(json, StoreJson.Options) ?? new ServiceData();
    }
}

internal sealed class LogEntry
{
    public string Time = string.Empty;
    public string Text = string.Empty;
}

internal static class SessionLogFile
{
    private static readonly object Gate = new();
    private static StreamWriter? _writer;
    private static string _path = string.Empty;

    public static string CurrentPath => _path;

    public static void Initialize()
    {
        lock (Gate)
            EnsureOpen();
    }

    private static void EnsureOpen()
    {
        if (_writer != null)
            return;
        try
        {
            string directory = Path.Combine(StoreFile.DataDirectory, "logs");
            Directory.CreateDirectory(directory);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(directory, "rss-" + stamp + ".log");
            int suffix = 1;
            while (File.Exists(path))
                path = Path.Combine(directory, "rss-" + stamp + "-" + (suffix++) + ".log");
            var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            _path = path;
            _writer.WriteLine("# Gwent Rank Secret Service session log " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            SecretServicePlugin.Logger.LogInfo($"[RSS] Session log: {path}");
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not open session log: {ex.Message}");
        }
    }

    public static void Append(string time, string text)
    {
        lock (Gate)
        {
            EnsureOpen();
            try
            {
                _writer?.WriteLine($"[{time}] {text}");
            }
            catch (Exception ex)
            {
                SecretServicePlugin.Logger.LogWarning($"[RSS] Could not write session log: {ex.Message}");
            }
        }
    }
}

internal sealed class OpponentRecord
{
    public string Id = string.Empty;
    public string Name = string.Empty;
    public string FirstSeenUtc = string.Empty;
    public string LastSeenUtc = string.Empty;
    public int Encounters;
    public string LastFaction = string.Empty;
    public int LastLeaderTemplateId;
    public OpponentProfile Profile = new();
    public List<SavedDeck> Decks = new();
}

internal sealed class OpponentProfile
{
    public bool Available;
    public string FetchedAtUtc = string.Empty;
    public string Username = string.Empty;
    public int Score;
    public int Position;
    public int RankId;
    public bool IsPro;
    public int Wins;
    public int Losses;
    public int Draws;
    public int Games;
    public List<FactionGamesStat> FactionStats = new();
    public List<FactionProgressStat> FactionProgress = new();

    public FactionGamesStat? FindFaction(string faction)
    {
        for (int i = 0; i < FactionStats.Count; i++)
        {
            if (FactionStats[i].Faction == faction)
                return FactionStats[i];
        }
        return null;
    }

    public FactionProgressStat? FindFactionProgress(string faction)
    {
        for (int i = 0; i < FactionProgress.Count; i++)
        {
            if (FactionProgress[i].Faction == faction)
                return FactionProgress[i];
        }
        return null;
    }
}

internal sealed class FactionGamesStat
{
    public string Faction = string.Empty;
    public int Wins;
    public int Losses;
    public int Draws;
    public int Games;
}

internal sealed class FactionProgressStat
{
    public string Faction = string.Empty;
    public int CurrentScore;
    public int PeakScore;
    public int Games;
}

internal sealed class SavedDeck
{
    public string Id = string.Empty;
    public string DeckHash = string.Empty;
    public string Source = "import";
    public string Name = string.Empty;
    public string Faction = string.Empty;
    public int LeaderTemplateId;
    public int StratagemTemplateId;
    public int AbilityId;
    public int ProvisionCost;
    public string FirstSeenUtc = string.Empty;
    public string LastSeenUtc = string.Empty;
    public int TimesSeen;
    public List<SavedCard> Cards = new();

    public int TotalCardCount
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Cards.Count; i++)
                total += Math.Max(0, Cards[i].Count);
            return total;
        }
    }
}

internal sealed class SavedCard
{
    public int TemplateId;
    public int Count;
}

internal static class StoreJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };
}

internal static class StoreFile
{
    public static string DataDirectory =>
        Path.Combine(Path.GetDirectoryName(typeof(StoreFile).Assembly.Location) ?? ".", "RankSecretService");

    public static string AccountId { get; private set; } = string.Empty;

    public static string LegacyDataPath => Path.Combine(DataDirectory, "rank_secret_service.json");

    public static string DataPath =>
        AccountId.Length == 0
            ? LegacyDataPath
            : Path.Combine(DataDirectory, "rank_secret_service." + AccountId + ".json");

    private static string DataPathFor(string accountId)
    {
        return accountId.Length == 0
            ? LegacyDataPath
            : Path.Combine(DataDirectory, "rank_secret_service." + accountId + ".json");
    }

    public static void SelectAccount(string accountId)
    {
        AccountId = accountId ?? string.Empty;
    }

    public static ServiceData Load()
    {
        string accountId = AccountId;
        string dataPath = DataPath;
        try
        {
            if (File.Exists(dataPath))
                return ReadStore(dataPath, accountId);

            if (accountId.Length > 0 && File.Exists(LegacyDataPath))
            {
                // v0.9 and earlier used one global store without ownership. The
                // legacy store has no owner information, so it belongs to the
                // first account that logs in after the upgrade. Afterwards the
                // legacy file is moved away so a second account starts clean.
                ServiceData migrated = ReadStore(LegacyDataPath, accountId);
                migrated.SchemaVersion = 2;
                Save(migrated);
                try
                {
                    string archive = Path.Combine(DataDirectory,
                        "rank_secret_service.legacy-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json");
                    File.Move(LegacyDataPath, archive);
                    SecretServicePlugin.Logger.LogInfo(
                        $"[RSS] Migrated legacy store to account {accountId}; archive: {archive}");
                }
                catch (Exception ex)
                {
                    SecretServicePlugin.Logger.LogWarning($"[RSS] Could not archive legacy store: {ex.Message}");
                }
                return migrated;
            }
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not read store: {ex}");
            try
            {
                if (File.Exists(dataPath))
                {
                    string backup = dataPath + ".invalid-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                    File.Copy(dataPath, backup, true);
                }
            }
            catch
            {
                // Ignore backup failures; the old file remains untouched.
            }
        }
        return new ServiceData { OwnerUserId = accountId };
    }

    /// <summary>
    /// Reads the current account (including legacy migration via Load()) plus
    /// every other per-account file in the data directory. Returns them keyed
    /// by their account id. The caller combines them for the shared library
    /// view while retaining each account's own ServiceData for saving.
    /// </summary>
    public static Dictionary<string, ServiceData> LoadAllAccounts(string currentAccountId)
    {
        var accounts = new Dictionary<string, ServiceData>(StringComparer.Ordinal);
        SelectAccount(currentAccountId);
        accounts[currentAccountId] = Load();
        try
        {
            if (!Directory.Exists(DataDirectory))
                return accounts;
            foreach (string path in Directory.EnumerateFiles(DataDirectory, "rank_secret_service.*.json"))
            {
                string fileName = Path.GetFileName(path);
                const string prefix = "rank_secret_service.";
                if (!fileName.StartsWith(prefix, StringComparison.Ordinal) ||
                    !fileName.EndsWith(".json", StringComparison.Ordinal))
                    continue;
                string id = fileName.Substring(prefix.Length, fileName.Length - prefix.Length - 5);
                if (id.Length == 0 || id == currentAccountId)
                    continue;
                bool digits = true;
                for (int i = 0; i < id.Length; i++)
                {
                    if (!char.IsDigit(id[i]))
                    {
                        digits = false;
                        break;
                    }
                }
                if (!digits)
                    continue;
                accounts[id] = ReadStore(path, id);
            }
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not enumerate account stores: {ex.Message}");
        }
        return accounts;
    }

    private static ServiceData ReadStore(string path, string accountId)
    {
        try
        {
            string json = File.ReadAllText(path);
            ServiceData data = JsonSerializer.Deserialize<ServiceData>(json, StoreJson.Options) ?? new ServiceData();
            data.Opponents ??= new();
            data.ImportedGameIds ??= new();
            data.Logs ??= new();
            data.OwnerUserId = accountId;
            return data;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not read account store {path}: {ex.Message}");
            BackupInvalidStore(path);
            return new ServiceData { OwnerUserId = accountId };
        }
    }

    private static void BackupInvalidStore(string path)
    {
        try
        {
            if (!File.Exists(path))
                return;
            string backup = path + ".invalid-" +
                            DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            if (File.Exists(backup))
                backup += "-" + DateTime.Now.ToString("fff", CultureInfo.InvariantCulture);
            File.Copy(path, backup, false);
            SecretServicePlugin.Logger.LogWarning($"[RSS] Account store backup: {backup}");
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not back up invalid account store: {ex.Message}");
        }
    }

    public static void Save(ServiceData data)
    {
        SaveAccount(AccountId, data);
    }

    public static void SaveAccount(string accountId, ServiceData data)
    {
        if (accountId.Length == 0)
            return;
        try
        {
            data.OwnerUserId = accountId;
            Directory.CreateDirectory(DataDirectory);
            string path = DataPathFor(accountId);
            string temp = path + ".tmp";
            string json = JsonSerializer.Serialize(data, StoreJson.Options);
            File.WriteAllText(temp, json, new System.Text.UTF8Encoding(false));
            File.Move(temp, path, true);
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not save store: {ex}");
        }
    }

    /// <summary>Deletes all local account data files after the user confirms "清空全部".</summary>
    public static bool ClearAllAccountFiles()
    {
        var paths = new List<string>();
        try
        {
            if (!Directory.Exists(DataDirectory))
                return true;
            foreach (string path in Directory.EnumerateFiles(DataDirectory))
            {
                string name = Path.GetFileName(path);
                if (name.StartsWith("rank_secret_service", StringComparison.Ordinal))
                    paths.Add(path);
            }
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not clear all account files: {ex.Message}");
            return false;
        }
        bool success = true;
        for (int i = 0; i < paths.Count; i++)
        {
            try
            {
                File.Delete(paths[i]);
            }
            catch (Exception ex)
            {
                success = false;
                SecretServicePlugin.Logger.LogWarning(
                    $"[RSS] Could not delete account file {paths[i]}: {ex.Message}");
            }
        }
        return success;
    }
}

internal static class FactionCatalog
{
    public static readonly string[] Canonical =
    {
        "Monster", "Nilfgaard", "NorthernKingdom", "Scoiatael", "Skellige", "Syndicate"
    };

    public static readonly string[] Chinese =
    {
        "怪兽", "尼弗迦德", "北方领域", "松鼠党", "史凯利杰", "辛迪加"
    };

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        string s = value.Trim();
        switch (s.ToLowerInvariant())
        {
            case "monster":
            case "monsters":
                return "Monster";
            case "nilfgaard":
                return "Nilfgaard";
            case "northernkingdom":
            case "northernrealms":
                return "NorthernKingdom";
            case "scoiatael":
                return "Scoiatael";
            case "skellige":
                return "Skellige";
            case "syndicate":
                return "Syndicate";
            default:
                return s;
        }
    }

    public static int IndexOf(string? value)
    {
        string s = Normalize(value);
        for (int i = 0; i < Canonical.Length; i++)
        {
            if (Canonical[i] == s)
                return i;
        }
        return -1;
    }

    public static string Display(string? value)
    {
        int i = IndexOf(value);
        return i >= 0 ? Chinese[i] : (value ?? string.Empty);
    }

    public static EFactionId ToEnum(string? value)
    {
        switch (Normalize(value))
        {
            case "Monster": return EFactionId.Monsters;
            case "Nilfgaard": return EFactionId.Nilfgaard;
            case "NorthernKingdom": return EFactionId.NorthernRealms;
            case "Scoiatael": return EFactionId.Scoiatael;
            case "Skellige": return EFactionId.Skellige;
            case "Syndicate": return EFactionId.Syndicate;
            default: return 0;
        }
    }

    public static string FromEnum(EFactionId faction)
    {
        switch (faction)
        {
            case EFactionId.Monsters: return "Monster";
            case EFactionId.Nilfgaard: return "Nilfgaard";
            case EFactionId.NorthernRealms: return "NorthernKingdom";
            case EFactionId.Scoiatael: return "Scoiatael";
            case EFactionId.Skellige: return "Skellige";
            case EFactionId.Syndicate: return "Syndicate";
            default: return string.Empty;
        }
    }
}

internal static class UtcDate
{
    public static bool TryParse(string? text, out DateTimeOffset value)
    {
        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out value);
    }

    public static string ToIso(DateTimeOffset value)
    {
        return value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
    }

    public static int Compare(string? a, string? b)
    {
        bool oka = TryParse(a, out DateTimeOffset da);
        bool okb = TryParse(b, out DateTimeOffset db);
        if (!oka && !okb) return 0;
        if (!oka) return -1;
        if (!okb) return 1;
        return da.CompareTo(db);
    }
}

internal static class DeckIdentity
{
    public static string Compute(string faction, int leaderId, int stratagemId, IEnumerable<SavedCard> cards)
    {
        var sb = new StringBuilder();
        sb.Append(FactionCatalog.Normalize(faction)).Append('|').Append(leaderId).Append('|').Append(stratagemId).Append('|');
        foreach (SavedCard card in cards.OrderBy(c => c.TemplateId))
            sb.Append(card.TemplateId).Append('x').Append(card.Count).Append(',');
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
