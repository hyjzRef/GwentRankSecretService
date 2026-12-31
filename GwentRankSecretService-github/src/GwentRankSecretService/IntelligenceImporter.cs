using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace GwentRankSecretService;

internal sealed class ImportContext
{
    public string Token = string.Empty;
    public string UserId = string.Empty;
    public ulong SeasonId;
    public string SeasonName = string.Empty;
    public DateTimeOffset SeasonStartUtc;
    public DateTimeOffset SeasonEndUtc;
}

internal sealed class ImportOutcome
{
    public ServiceData Store = new();
    public int NewGames;
    public int NewOpponents;
    public int NewDecks;
    public int ProfilesUpdated;
    public int ProfilesFailed;
    public int SkippedGames;
    public string LatestOpponentId = string.Empty;
}

internal static class IntelligenceImporter
{
    private const string GamesBase = "https://gwent-games-log.gog.com/users/{0}/games";
    private const string RankingBase = "https://gwent-rankings.gog.com/ranked_2_0/seasons/{0}/users/{1}";
    private const string GameVersion = "11.10.0";
    private const string Operation = "4646285001187860130";
    private const string Session = "7413118591381967144";

    private static readonly JsonSerializerOptions ApiJson = new()
    {
        IncludeFields = true,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly Regex PremiumCardRegex =
        new(@"\[(\d{6}),\s*IsPremium:\s*(?:true|false)\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static Task<ImportOutcome> ImportAsync(
        ServiceData source,
        ImportContext context,
        Action<string>? progress)
    {
        return ImportCoreAsync(source, context, progress, false, 40);
    }

    public static Task<ImportOutcome> ImportIncrementalAsync(
        ServiceData source,
        ImportContext context,
        Action<string>? progress)
    {
        return ImportCoreAsync(source, context, progress, true, 40);
    }

    public static Task<ImportOutcome> ImportRecentPageAsync(
        ServiceData source,
        ImportContext context,
        Action<string>? progress)
    {
        return ImportCoreAsync(source, context, progress, true, 1);
    }

    private static async Task<ImportOutcome> ImportCoreAsync(
        ServiceData source,
        ImportContext context,
        Action<string>? progress,
        bool stopAtKnownGame,
        int maxPages)
    {
        if (string.IsNullOrWhiteSpace(context.Token))
            throw new InvalidOperationException("未取得游戏会话 token，请确认当前账号已登录。");
        if (string.IsNullOrWhiteSpace(context.UserId))
            throw new InvalidOperationException("未取得当前用户 ID。");

        ServiceData working = source.Clone();
        working.UpdatedAtUtc = UtcDate.ToIso(DateTimeOffset.UtcNow);

        var outcome = new ImportOutcome { Store = working };
        var importedIds = new HashSet<string>(working.ImportedGameIds, StringComparer.Ordinal);
        var newIds = new List<string>();
        var seenOpponents = new HashSet<string>(StringComparer.Ordinal);
        int pages = 0;
        int nextPage = 1;

        using HttpClient client = CreateClient(context.Token);
        bool sawKnownGame = false;
        while (nextPage > 0 && pages < maxPages)
        {
            pages++;
            string url = string.Format(CultureInfo.InvariantCulture, GamesBase, context.UserId) +
                         $"?page={nextPage}&_version=30&_data_version=111000&_data_version_token=6542314&build_region=Global";
            progress?.Invoke($"正在读取战绩第 {nextPage} 页…");
            string json = await GetStringAsync(client, url, "games-log").ConfigureAwait(false);
            GamesPageJson? page;
            try
            {
                page = JsonSerializer.Deserialize<GamesPageJson>(json, ApiJson);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("游戏战绩 API 返回了无法解析的数据。", ex);
            }
            if (page?.items == null)
                break;

            for (int i = 0; i < page.items.Count; i++)
            {
                GameJson? game = page.items[i];
                if (game == null)
                    continue;
                if (!UtcDate.TryParse(game.date_finished, out DateTimeOffset finished))
                {
                    outcome.SkippedGames++;
                    continue;
                }
                if (!IsTrackedMode(game.game_type))
                    continue;

                string gameId = ElementText(game.id);
                if (string.IsNullOrEmpty(gameId))
                    continue;
                if (importedIds.Contains(gameId))
                {
                    sawKnownGame = true;
                    BackfillOpponentName(game, context, working);
                    continue;
                }

                if (!TryProcessGame(game, gameId, finished, context, working, seenOpponents,
                        outcome, importedIds, newIds))
                {
                    outcome.SkippedGames++;
                    continue;
                }
                outcome.NewGames++;
            }

            if (stopAtKnownGame && sawKnownGame)
                break;
            int next = ParseToken(page.next_page_token);
            if (next <= 0)
                break;
            nextPage = next;
        }

        if (newIds.Count > 0)
        {
            working.ImportedGameIds.AddRange(newIds);
            working.ImportedGameIds.Sort(StringComparer.Ordinal);
        }

        return outcome;
    }

    internal static async Task<OpponentProfile?> FetchOpponentProfileAsync(
        string token, string seasonId, string opponentId)
    {
        using HttpClient client = CreateClient(token);
        string url = string.Format(CultureInfo.InvariantCulture, RankingBase, seasonId, opponentId) + "?_version=30";
        string json = await GetStringAsync(client, url, "rankings").ConfigureAwait(false);
        ProfileJson? profile = JsonSerializer.Deserialize<ProfileJson>(json, ApiJson);
        if (profile == null)
            return null;
        var temp = new OpponentRecord { Id = opponentId };
        ApplyProfile(temp, profile);
        return temp.Profile;
    }

    public static async Task<string?> FetchOpponentNameAsync(string token, string seasonId, string opponentId)
    {
        try
        {
            using HttpClient client = CreateClient(token);
            string url = string.Format(CultureInfo.InvariantCulture, RankingBase, seasonId, opponentId) + "?_version=30";
            string json = await GetStringAsync(client, url, "rankings").ConfigureAwait(false);
            ProfileJson? profile = JsonSerializer.Deserialize<ProfileJson>(json, ApiJson);
            string? username = profile?.username?.Trim();
            return string.IsNullOrWhiteSpace(username) ? null : username;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogInfo($"[RSS] Priority name lookup skipped for {opponentId}: {ex.Message}");
            return null;
        }
    }

    public static async Task<Dictionary<string, string>> FetchRecentOpponentNamesAsync(string token, string userId)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using HttpClient client = CreateClient(token);
            string url = $"https://gwent-games-log.gog.com/users/{userId}/opponents?limit=5";
            string json = await GetStringAsync(client, url, "recent-opponents").ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                ReadRecentOpponentItems(root, result);
            }
            else if (root.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
            {
                ReadRecentOpponentItems(items, result);
            }
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Recent opponent name lookup failed: {ex.Message}");
        }
        return result;
    }

    private static void ReadRecentOpponentItems(JsonElement items, Dictionary<string, string> result)
    {
        int count = 0;
        foreach (JsonElement item in items.EnumerateArray())
        {
            if (count++ >= 5 || item.ValueKind != JsonValueKind.Object)
                continue;
            string id = string.Empty;
            if (item.TryGetProperty("user_id", out JsonElement idElement))
                id = ElementText(idElement);
            else if (item.TryGetProperty("id", out JsonElement altId))
                id = ElementText(altId);
            string username = item.TryGetProperty("username", out JsonElement nameElement) &&
                              nameElement.ValueKind == JsonValueKind.String
                ? (nameElement.GetString() ?? string.Empty).Trim()
                : string.Empty;
            if (id.Length > 0 && username.Length > 0)
                result[id] = username;
        }
    }

    private static bool TryProcessGame(
        GameJson game,
        string gameId,
        DateTimeOffset finished,
        ImportContext context,
        ServiceData store,
        HashSet<string> seenOpponents,
        ImportOutcome outcome,
        HashSet<string> importedIds,
        List<string> newIds)
    {
        if (!game.is_valid)
            return false;
        if (game.game_server?.players == null || game.players == null)
            return false;

        ServerPlayerJson? me = null;
        ServerPlayerJson? opponentPlayer = null;
        for (int i = 0; i < game.game_server.players.Count; i++)
        {
            ServerPlayerJson p = game.game_server.players[i];
            if (p == null)
                continue;
            string id = ElementText(p.Id);
            if (id == context.UserId)
                me = p;
            else
                opponentPlayer = p;
        }
        if (me == null || opponentPlayer == null)
            return false;

        string opponentId = ElementText(opponentPlayer.Id);
        if (string.IsNullOrEmpty(opponentId))
            return false;
        if (opponentPlayer.Deck == null || string.IsNullOrWhiteSpace(opponentPlayer.Deck.Content))
            return false;
        if (opponentPlayer.Deck.DeckUntrusted)
            return false;

        List<int> nums = ExtractTemplateIds(opponentPlayer.Deck.Content);
        if (nums.Count < 3)
            return false;

        int leaderId = opponentPlayer.Deck.Leader?.Id ?? 0;
        if (leaderId == 0)
            leaderId = nums[0];
        int stratagemId = nums[1];
        var cards = new Dictionary<int, int>();
        for (int i = 2; i < nums.Count; i++)
        {
            if (!cards.TryGetValue(nums[i], out int count))
                count = 0;
            cards[nums[i]] = count + 1;
        }
        if (cards.Count == 0)
            return false;

        OpponentRecord? opponent = store.FindOpponent(opponentId);
        bool isNewOpponent = opponent == null;
        if (opponent == null)
        {
            opponent = new OpponentRecord
            {
                Id = opponentId,
                FirstSeenUtc = UtcDate.ToIso(finished)
            };
            store.Opponents.Add(opponent);
        }

        string faction = FindOuterFaction(game, opponentId);
        if (string.IsNullOrEmpty(faction))
            faction = string.Empty;
        string importedUsername = FindOuterUsername(game, opponentId);
        if (importedUsername.Length > 0 &&
            !string.Equals(opponent.Name, importedUsername, StringComparison.Ordinal))
        {
            opponent.Name = importedUsername;
        }
        string finishedIso = UtcDate.ToIso(finished);

        if (UtcDate.Compare(finishedIso, opponent.FirstSeenUtc) < 0 || string.IsNullOrEmpty(opponent.FirstSeenUtc))
            opponent.FirstSeenUtc = finishedIso;
        bool newer = UtcDate.Compare(finishedIso, opponent.LastSeenUtc) > 0 ||
                     string.IsNullOrEmpty(opponent.LastSeenUtc);
        if (newer)
        {
            opponent.LastSeenUtc = finishedIso;
            opponent.LastFaction = faction;
            opponent.LastLeaderTemplateId = leaderId;
        }
        opponent.Encounters++;

        string hash = (opponentPlayer.Deck.DeckHash ?? string.Empty).Trim().ToLowerInvariant();
        if (hash.Length == 0)
            hash = ComputeDeckHash(faction, leaderId, stratagemId, cards);

        SavedDeck? existing = null;
        for (int i = 0; i < opponent.Decks.Count; i++)
        {
            if (opponent.Decks[i].DeckHash == hash)
            {
                existing = opponent.Decks[i];
                break;
            }
        }

        if (existing == null)
        {
            existing = new SavedDeck
            {
                Id = hash,
                DeckHash = hash,
                Source = "import",
                Faction = FactionCatalog.Normalize(faction),
                LeaderTemplateId = leaderId,
                StratagemTemplateId = stratagemId,
                AbilityId = opponentPlayer.Deck.AbilityId,
                ProvisionCost = opponentPlayer.Deck.ProvisionCost,
                FirstSeenUtc = finishedIso,
                LastSeenUtc = finishedIso,
                TimesSeen = 0
            };
            for (int i = 2; i < nums.Count; i++)
            {
                int template = nums[i];
                SavedCard? entry = null;
                for (int j = 0; j < existing.Cards.Count; j++)
                {
                    if (existing.Cards[j].TemplateId == template)
                    {
                        entry = existing.Cards[j];
                        break;
                    }
                }
                if (entry == null)
                {
                    entry = new SavedCard { TemplateId = template };
                    existing.Cards.Add(entry);
                }
                entry.Count++;
            }
            opponent.Decks.Add(existing);
            outcome.NewDecks++;
        }

        if (UtcDate.Compare(finishedIso, existing.FirstSeenUtc) < 0 || string.IsNullOrEmpty(existing.FirstSeenUtc))
            existing.FirstSeenUtc = finishedIso;
        if (UtcDate.Compare(finishedIso, existing.LastSeenUtc) > 0 || string.IsNullOrEmpty(existing.LastSeenUtc))
            existing.LastSeenUtc = finishedIso;
        existing.TimesSeen++;

        importedIds.Add(gameId);
        newIds.Add(gameId);
        seenOpponents.Add(opponentId);
        if (isNewOpponent)
            outcome.NewOpponents++;
        return true;
    }

    private static string FindOuterFaction(GameJson game, string opponentId)
    {
        if (game.players == null)
            return string.Empty;
        for (int i = 0; i < game.players.Count; i++)
        {
            OuterPlayerJson? p = game.players[i];
            if (p != null && ElementText(p.id) == opponentId)
                return FactionCatalog.Normalize(p.deck_faction);
        }
        return string.Empty;
    }

    private static string FindOuterUsername(GameJson game, string opponentId)
    {
        if (game.players == null)
            return string.Empty;
        for (int i = 0; i < game.players.Count; i++)
        {
            OuterPlayerJson? p = game.players[i];
            if (p != null && ElementText(p.id) == opponentId)
                return (p.username ?? string.Empty).Trim();
        }
        return string.Empty;
    }

    private static void BackfillOpponentName(GameJson game, ImportContext context, ServiceData store)
    {
        if (game.game_server?.players == null)
            return;
        string opponentId = string.Empty;
        for (int i = 0; i < game.game_server.players.Count; i++)
        {
            ServerPlayerJson? p = game.game_server.players[i];
            if (p == null)
                continue;
            string id = ElementText(p.Id);
            if (id.Length > 0 && id != context.UserId)
            {
                opponentId = id;
                break;
            }
        }
        if (opponentId.Length == 0)
            return;
        OpponentRecord? opponent = store.FindOpponent(opponentId);
        if (opponent == null || !string.IsNullOrWhiteSpace(opponent.Name))
            return;
        string username = FindOuterUsername(game, opponentId);
        if (username.Length > 0)
            opponent.Name = username;
    }

    private static bool IsTrackedMode(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode))
            return false;
        return string.Equals(mode, "ranked_2_0", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "pro_ladder", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "proladder", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "quick", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "online_tournament", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "tournament", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "friend", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "friendly", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "ranked", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(mode, "classic", StringComparison.OrdinalIgnoreCase);
    }

    private static void ApplyProfile(OpponentRecord opponent, ProfileJson profile)
    {
        var result = new OpponentProfile
        {
            Available = true,
            FetchedAtUtc = UtcDate.ToIso(DateTimeOffset.UtcNow),
            Username = profile.username ?? string.Empty,
            Score = profile.score,
            Position = profile.position,
            RankId = profile.rank_id,
            IsPro = profile.rank_id == 0 && profile.score > 0,
            Wins = profile.wins_count,
            Losses = profile.losses_count,
            Draws = profile.draws_count,
            Games = profile.games_count
        };
        if (!string.IsNullOrWhiteSpace(result.Username))
            opponent.Name = result.Username;

        if (profile.faction_games_stats != null)
        {
            for (int i = 0; i < profile.faction_games_stats.Length; i++)
            {
                FactionGamesEntryJson? entry = profile.faction_games_stats[i];
                if (entry?.faction_games_stats == null)
                    continue;
                string faction = FactionCatalog.Normalize(entry.faction);
                if (string.IsNullOrEmpty(faction))
                    continue;
                FactionGamesJson s = entry.faction_games_stats;
                result.FactionStats.Add(new FactionGamesStat
                {
                    Faction = faction,
                    Wins = s.wins_count,
                    Losses = s.losses_count,
                    Draws = s.draws_count,
                    Games = s.games_count
                });
            }
        }

        if (profile.faction_progressions != null)
        {
            for (int i = 0; i < profile.faction_progressions.Length; i++)
            {
                FactionProgressionEntryJson? entry = profile.faction_progressions[i];
                if (entry?.faction_progression == null)
                    continue;
                string faction = FactionCatalog.Normalize(entry.faction);
                if (string.IsNullOrEmpty(faction))
                    continue;
                FactionProgressionJson s = entry.faction_progression;
                result.FactionProgress.Add(new FactionProgressStat
                {
                    Faction = faction,
                    CurrentScore = s.real_score,
                    PeakScore = s.real_score_peak,
                    Games = s.games_count
                });
            }
        }

        opponent.Profile = result;
    }

    private static List<int> ExtractTemplateIds(string content)
    {
        var result = new List<int>();
        MatchCollection matches = PremiumCardRegex.Matches(content);
        if (matches.Count >= 3)
        {
            for (int i = 0; i < matches.Count; i++)
            {
                if (int.TryParse(matches[i].Groups[1].Value, NumberStyles.None,
                        CultureInfo.InvariantCulture, out int id))
                    result.Add(id);
            }
            return result;
        }

        // Be permissive if CDPR changes the human-readable metadata around the IDs.
        // The historical gwentgg parser also falls back to six-digit IDs.
        foreach (Match m in Regex.Matches(content, @"\b\d{6}\b"))
        {
            if (int.TryParse(m.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
                result.Add(id);
        }
        return result;
    }

    private static string ComputeDeckHash(
        string faction, int leaderId, int stratagemId, Dictionary<int, int> cards)
    {
        var sb = new StringBuilder();
        sb.Append(faction).Append('|').Append(leaderId).Append('|').Append(stratagemId).Append('|');
        foreach (KeyValuePair<int, int> pair in cards.OrderBy(p => p.Key))
            sb.Append(pair.Key).Append('x').Append(pair.Value).Append(',');
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    internal static HttpClient CreateClient(string token)
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent", "UnityPlayer/2021.3.15f1 (UnityWebRequest/1.0, libcurl/7.84.0-DEV)");
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Unity-Version", "2021.3.15f1");
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Game-BI-Platform", "GOG");
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Game-Version", GameVersion);
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Operation", Operation);
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Session", Session);
        string auth = token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? token
            : "Bearer " + token;
        client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", auth);
        return client;
    }

    internal static async Task<string> GetStringAsync(HttpClient client, string url, string label)
    {
        using HttpResponseMessage response = await client.GetAsync(url).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"{label} 请求失败：HTTP {(int)response.StatusCode} {response.ReasonPhrase}。" +
                (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden
                    ? "游戏 token 可能已过期，请重新登录游戏。" : string.Empty));
        }
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }

    private static string ElementText(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.String)
            return e.GetString() ?? string.Empty;
        if (e.ValueKind == JsonValueKind.Number)
            return e.GetRawText();
        return string.Empty;
    }

    private static int ParseToken(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int n))
            return n;
        if (e.ValueKind == JsonValueKind.String &&
            int.TryParse(e.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int s))
            return s;
        return 0;
    }

    private sealed class GamesPageJson
    {
        public int total_count;
        public JsonElement next_page_token;
        public List<GameJson>? items;
    }

    private sealed class GameJson
    {
        public JsonElement id;
        public string? game_type;
        public string? date_finished;
        public JsonElement winner;
        public bool is_valid;
        public List<OuterPlayerJson>? players;
        public GameServerJson? game_server;
    }

    private sealed class OuterPlayerJson
    {
        public JsonElement id;
        public string? username;
        public string? deck_faction;
        public string? deck_name;
    }

    private sealed class GameServerJson
    {
        public List<ServerPlayerJson>? players;
        public JsonElement starting_player;
    }

    private sealed class ServerPlayerJson
    {
        public JsonElement Id;
        public int Rank;
        public int MMR;
        public DeckJson? Deck;
    }

    private sealed class DeckJson
    {
        public int ProvisionCost;
        public int AbilityId;
        public LeaderJson? Leader;
        public string? Content;
        public string? DeckHash;
        public bool DeckUntrusted;
    }

    private sealed class LeaderJson
    {
        public int Id;
    }

    private sealed class ProfileJson
    {
        public string? username;
        public int score;
        public int position;
        public int rank_id;
        public int wins_count;
        public int losses_count;
        public int draws_count;
        public int games_count;
        public FactionGamesEntryJson[]? faction_games_stats;
        public FactionProgressionEntryJson[]? faction_progressions;
    }

    private sealed class FactionGamesEntryJson
    {
        public string faction = string.Empty;
        public FactionGamesJson? faction_games_stats;
    }

    private sealed class FactionGamesJson
    {
        public int wins_count;
        public int losses_count;
        public int draws_count;
        public int games_count;
    }

    private sealed class FactionProgressionEntryJson
    {
        public string faction = string.Empty;
        public FactionProgressionJson? faction_progression;
    }

    private sealed class FactionProgressionJson
    {
        public int real_score;
        public int real_score_peak;
        public int games_count;
        public int unlocked_score;
        public bool is_used_for_score_calculation;
    }
}
