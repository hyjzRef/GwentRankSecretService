using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using GwentGameplay;
using GwentUnity;
using GwentVisuals;
using GwentWebServiceClient.DTO;
using Il2CppInterop.Runtime;
using Localization;
using TMPro;
using UnityEngine;

namespace GwentRankSecretService;

internal sealed class PlayerDeckOption
{
    public CollectionDeck Deck = null!;
    public string Name = string.Empty;
    public string Faction = string.Empty;
    public string LeaderName = string.Empty;
    public string Subtitle = string.Empty;
}

internal static class RuntimeBridge
{
    private static int _pendingSaveVerifications;
    private static int _pendingCollectionReload;

    public static string TryGetAccessToken()
    {
        try
        {
            var facade = UnityGwentWSFasade.Instance?.WSFasade;
            string token = facade?.AccessTokenProvider?.AccessToken?.RawToken ?? string.Empty;
            return token.Trim();
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogInfo($"[RSS] Could not read access token: {ex.Message}");
            return string.Empty;
        }
    }

    public static string TryGetCurrentUserId()
    {
        try
        {
            ulong id = ProfileManager.Instance?.CurrentUserId ?? 0;
            if (id != 0)
                return id.ToString(CultureInfo.InvariantCulture);

            var facade = UnityGwentWSFasade.Instance;
            if (facade != null && facade.CurrentUserID != 0)
                return facade.CurrentUserID.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogInfo($"[RSS] Could not read current user id: {ex.Message}");
        }
        return string.Empty;
    }

    public static bool TryGetSeason(out ImportContext context)
    {
        context = new ImportContext();
        try
        {
            var season = ProfileManager.Instance?.RankManager?.CurrentSeason;
            if (season == null || season.Id == 0)
                return false;
            context.SeasonId = season.Id;
            context.SeasonName = season.Name ?? string.Empty;
            context.SeasonStartUtc = ToUtc(season.StartDate);
            context.SeasonEndUtc = ToUtc(season.EndDate);
            context.UserId = TryGetCurrentUserId();
            context.Token = TryGetAccessToken();
            return context.SeasonEndUtc > context.SeasonStartUtc;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not read current season: {ex}");
            return false;
        }
    }

    public static bool TryGetCredentials(out string token, out string userId)
    {
        token = TryGetAccessToken();
        userId = TryGetCurrentUserId();
        return !string.IsNullOrWhiteSpace(token) && !string.IsNullOrWhiteSpace(userId);
    }

    public static bool IsGameReadyForIntelligence()
    {
        try
        {
            var app = GwentApp.Instance;
            if (app == null || !app.EverythingSetup)
            {
                _readyObserved = false;
                return false;
            }
            var facade = UnityGwentWSFasade.Instance;
            if (facade == null || !facade.IsLoggedIn)
            {
                _readyObserved = false;
                return false;
            }
            var profileManager = ProfileManager.Instance;
            if (profileManager == null || profileManager.CurrentUser == null)
            {
                _readyObserved = false;
                return false;
            }
            if (app.UX == null || !app.UX.IsInitialized)
            {
                _readyObserved = false;
                return false;
            }
            if (profileManager.CurrentUserId == 0)
            {
                _readyObserved = false;
                return false;
            }
            if (!_readyObserved)
            {
                if (HasVisibleLoadingScreen() || HasActiveLoadingText())
                    return false;
                _readyObserved = true;
            }
            return true;
        }
        catch
        {
            _readyObserved = false;
            return false;
        }
    }

    private static bool _readyObserved;

    private static bool HasVisibleLoadingScreen()
    {
        try
        {
            var screens = Resources.FindObjectsOfTypeAll<UILoadingScreenBase>();
            for (int i = 0; i < screens.Count; i++)
            {
                UILoadingScreenBase screen = screens[i];
                if (screen != null && screen.gameObject.activeInHierarchy)
                    return true;
            }
        }
        catch
        {
            // If the screen type is unavailable, keep the rest of the readiness gate.
        }
        return false;
    }

    private static bool HasActiveLoadingText()
    {
        try
        {
            var texts = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>();
            for (int i = 0; i < texts.Count; i++)
            {
                TextMeshProUGUI text = texts[i];
                if (text == null || text.gameObject == null || !text.gameObject.activeInHierarchy)
                    continue;
                string value = text.text ?? string.Empty;
                if (value.Contains("加载中") || value.Contains("Loading"))
                    return true;
            }
        }
        catch
        {
            // Keep availability conservative if the text scan cannot run.
        }
        return false;
    }

    private static DateTimeOffset ToUtc(Il2CppSystem.DateTime value)
    {
        // The season data comes from the game's IL2CPP DateTime struct. Its UTC
        // payload is what the rankings API uses for season boundaries.
        return new DateTimeOffset(value.Ticks, TimeSpan.Zero);
    }

    public static string GetCardName(int templateId)
    {
        try
        {
            string localized = LocalizationHelper.GetCardName(templateId);
            if (!string.IsNullOrWhiteSpace(localized))
                return localized;
        }
        catch
        {
            // Fall back to the runtime template name below.
        }

        try
        {
            var runtime = GwentApp.Instance?.SharedData?.GetSharedRuntimeTemplate(templateId);
            if (runtime?.Template != null && !string.IsNullOrWhiteSpace(runtime.Template.DebugName))
                return runtime.Template.DebugName;
        }
        catch
        {
            // Ignore and return a stable placeholder.
        }
        return $"卡牌 {templateId}";
    }

    public static int GetProvision(int templateId)
    {
        try
        {
            var runtime = GwentApp.Instance?.SharedData?.GetSharedRuntimeTemplate(templateId);
            if (runtime?.Template != null)
                return Math.Max(0, runtime.Template.Provision);
        }
        catch
        {
            // Ignore.
        }
        return 0;
    }

    public static string GetCardTooltipDescription(int templateId)
    {
        if (templateId <= 0)
            return string.Empty;
        try
        {
            Card? card = UICardHelpers.CreateCard(new CardDefinition(templateId, false));
            if (card == null)
                return string.Empty;
            // Keep the original rich-text markup: the card tooltip uses a
            // parchment background so the game's keyword colors stay readable.
            return LocalizationHelper.GetTooltipDescription(card) ?? string.Empty;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogInfo(
                $"[RSS] Could not build card tooltip for {templateId}: {ex.Message}");
            return string.Empty;
        }
    }

    public static string GetCardCategories(int templateId)
    {
        if (templateId <= 0)
            return string.Empty;
        try
        {
            Card? card = UICardHelpers.CreateCard(new CardDefinition(templateId, false));
            if (card == null)
                return string.Empty;
            return LocalizationHelper.LocalizeCategories(card) ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string GetCardTypeLabel(int templateId)
    {
        if (templateId <= 0)
            return string.Empty;
        try
        {
            var template = GwentApp.Instance?.SharedData?.GetSharedRuntimeTemplate(templateId)?.Template;
            if (template == null)
                return string.Empty;
            return template.Type switch
            {
                ECardType.Leader => "领袖",
                ECardType.Special => "法术",
                ECardType.Unit => "单位",
                ECardType.Artifact => "神器",
                ECardType.Stratagem => "策略",
                _ => string.Empty
            };
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string GetCardFactionKey(int templateId)
    {
        if (templateId <= 0)
            return string.Empty;
        try
        {
            var template = GwentApp.Instance?.SharedData?.GetSharedRuntimeTemplate(templateId)?.Template;
            if (template == null)
                return string.Empty;
            string key = FactionCatalog.FromEnum(template.FactionId);
            if (key.Length > 0)
                return key;
            return template.FactionId == EFactionId.Neutral ? "Neutral" : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    public static int SumCardProvisions(SavedDeck deck)
    {
        int sum = 0;
        for (int i = 0; i < deck.Cards.Count; i++)
            sum += deck.Cards[i].Count * GetProvision(deck.Cards[i].TemplateId);
        return sum;
    }

    public static OpponentDeckSnapshot BuildViewDeck(SavedDeck saved)
    {
        var entries = new List<(int TemplateId, int Count, int Provision)>();
        for (int i = 0; i < saved.Cards.Count; i++)
        {
            SavedCard c = saved.Cards[i];
            if (c.Count <= 0 || c.TemplateId <= 0)
                continue;
            entries.Add((c.TemplateId, c.Count, GetProvision(c.TemplateId)));
        }
        entries.Sort((a, b) =>
        {
            int cmp = b.Provision.CompareTo(a.Provision);
            return cmp != 0 ? cmp : a.TemplateId.CompareTo(b.TemplateId);
        });

        var snapshot = new OpponentDeckSnapshot
        {
            IsMultiplayer = true,
            OpponentFaction = FactionCatalog.ToEnum(saved.Faction),
            LeaderTemplateId = saved.LeaderTemplateId,
            LeaderProvision = GetProvision(saved.LeaderTemplateId)
        };

        ushort instance = 1;
        for (int i = 0; i < entries.Count; i++)
        {
            for (int n = 0; n < entries[i].Count; n++)
            {
                var slot = new OpponentCardSlot
                {
                    InstanceId = instance++,
                    Known = true,
                    Order = snapshot.Cards.Count,
                    Definition = new CardDefinition(entries[i].TemplateId, false),
                    Provision = entries[i].Provision
                };
                snapshot.Cards.Add(slot);
            }
        }
        return snapshot;
    }

    public static bool TryGetOnlineCollection(out OnlineCollectionController online, out ACollectionController current)
    {
        online = null!;
        current = null!;
        try
        {
            current = CollectionManager.Instance?.CurrentController!;
            if (current == null)
                return false;
            online = current.TryCast<OnlineCollectionController>()!;
            return online != null && online.Data != null;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogInfo($"[RSS] Collection not available: {ex.Message}");
            return false;
        }
    }

    public static List<PlayerDeckOption> ReadPlayerDeckOptions()
    {
        var result = new List<PlayerDeckOption>();
        try
        {
            if (!TryGetOnlineCollection(out OnlineCollectionController online, out _))
                return result;
            SecretServicePlugin.Logger.LogInfo($"[RSS] Player library initialized={online.IsInitialized}.");
            if (!online.IsInitialized)
                return result;
            var decks = online.Data.GetDeckList();
            if (decks == null)
                return result;
            for (int i = 0; i < decks.Count; i++)
            {
                CollectionDeck deck = decks[i];
                if (deck == null)
                    continue;
                if (deck.IsStarterDeck)
                    continue;
                string leader = string.Empty;
                if (deck.LeaderAbilityCard != null)
                    leader = GetCardName(deck.LeaderAbilityCard.Definition.TemplateId);
                result.Add(new PlayerDeckOption
                {
                    Deck = deck,
                    Name = string.IsNullOrWhiteSpace(deck.LocalizedName) ? (deck.Name ?? string.Empty) : deck.LocalizedName,
                    Faction = FactionCatalog.FromEnum(deck.Faction),
                    LeaderName = leader,
                    Subtitle = $"{FactionCatalog.Display(FactionCatalog.FromEnum(deck.Faction))} · {leader}"
                });
            }
            SecretServicePlugin.Logger.LogInfo($"[RSS] Player library decks={result.Count}.");
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not read player decks: {ex}");
        }
        return result;
    }

    public static SavedDeck? BuildPlayerLibrarySnapshot(CollectionDeck deck)
    {
        try
        {
            CollectionCard? leader = deck.LeaderAbilityCard;
            if (leader == null)
                return null;
            CollectionCard? stratagem = deck.StratagemCard;
            int leaderId = leader.Definition.TemplateId;
            int stratagemId = stratagem != null ? stratagem.Definition.TemplateId : 0;
            var byTemplate = new Dictionary<int, int>();
            var cards = deck.GetUniqueCardList(false, false);
            if (cards == null)
                return null;
            for (int i = 0; i < cards.Count; i++)
            {
                CollectionCard card = cards[i];
                if (card == null)
                    continue;
                int count = deck.GetCardCount(card);
                int template = card.Definition.TemplateId;
                if (count <= 0 || template <= 0)
                    continue;
                if (!byTemplate.TryGetValue(template, out int old))
                    old = 0;
                byTemplate[template] = old + count;
            }
            if (byTemplate.Count == 0)
                return null;

            string faction = FactionCatalog.FromEnum(deck.Faction);
            var saved = new SavedDeck
            {
                Source = "player_library",
                Name = string.IsNullOrWhiteSpace(deck.LocalizedName) ? (deck.Name ?? string.Empty) : deck.LocalizedName,
                Faction = faction,
                LeaderTemplateId = leaderId,
                StratagemTemplateId = stratagemId,
                AbilityId = deck.AbilityId,
                ProvisionCost = 150 + GetProvision(leaderId),
                FirstSeenUtc = UtcDate.ToIso(DateTimeOffset.UtcNow),
                LastSeenUtc = UtcDate.ToIso(DateTimeOffset.UtcNow),
                TimesSeen = 1
            };
            foreach (KeyValuePair<int, int> pair in byTemplate)
                saved.Cards.Add(new SavedCard { TemplateId = pair.Key, Count = pair.Value });
            saved.DeckHash = DeckIdentity.Compute(saved.Faction, leaderId, stratagemId, saved.Cards);
            saved.Id = saved.DeckHash;
            return saved;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not snapshot player deck: {ex}");
            return null;
        }
    }

    public static bool TrySaveDeckToPlayerLibrary(
        SavedDeck saved,
        string opponentName,
        Action<string> report)
    {
        if (Volatile.Read(ref _pendingSaveVerifications) > 0)
        {
            report("上一次保存请求还在确认中，请稍候再试。");
            return false;
        }
        try
        {
            SecretServicePlugin.Logger.LogInfo($"[RSS] SaveDeckToLibrary start: opponent={opponentName}.");
            if (!TryGetOnlineCollection(out OnlineCollectionController online, out _))
            {
                report("失败：玩家牌组库尚未加载。");
                return false;
            }
            SecretServicePlugin.Logger.LogInfo($"[RSS] SaveDeckToLibrary online collection initialized={online.IsInitialized}.");
            if (!online.IsInitialized)
            {
                report("失败：玩家牌组库尚未加载完成，请稍后再试。");
                return false;
            }

            EFactionId faction = FactionCatalog.ToEnum(saved.Faction);
            if (faction == 0)
            {
                report("失败：牌组阵营无法识别。");
                return false;
            }

            CollectionData data = online.Data;
            CollectionCard? leader = data.GetCard(new CardDefinition(saved.LeaderTemplateId, false));
            if (leader == null)
            {
                report("失败：无法在玩家牌库中找到该领袖。");
                return false;
            }
            leader = PickOwnedCard(data, saved.LeaderTemplateId, false) ?? leader;
            if (GetOwnedInstanceCount(leader) <= 0)
            {
                report("失败：玩家牌库中没有可用于保存该牌组的领袖卡。");
                return false;
            }

            string deckName = BuildDeckName(data, GetCardName(saved.LeaderTemplateId));
            SecretServicePlugin.Logger.LogInfo($"[RSS] SaveDeckToLibrary creating deck name='{deckName}', faction={faction}, leader={saved.LeaderTemplateId}.");
            var deck = new CollectionDeck(0UL, deckName, faction, new DefaultDeckValidatorRuleSet());
            SecretServicePlugin.Logger.LogInfo("[RSS] SaveDeckToLibrary deck object created.");
            deck.SetLeaderCard(leader, false);
            SecretServicePlugin.Logger.LogInfo("[RSS] SaveDeckToLibrary leader set.");
            if (saved.StratagemTemplateId > 0)
            {
                CollectionCard? strat = PickOwnedCard(data, saved.StratagemTemplateId, false);
                if (strat != null)
                    deck.SetStratagemCard(strat);
                if (strat == null || GetOwnedInstanceCount(strat) <= 0)
                {
                    report("失败：玩家牌库中没有可用于保存该牌组的先手优势卡。");
                    return false;
                }
            }
            SecretServicePlugin.Logger.LogInfo("[RSS] SaveDeckToLibrary stratagem set.");

            int added = 0;
            int missing = 0;
            int expected = 0;
            var missingNames = new List<string>();
            for (int i = 0; i < saved.Cards.Count; i++)
            {
                SavedCard card = saved.Cards[i];
                expected += card.Count;
                int remaining = card.Count;
                for (int premium = 0; premium <= 1 && remaining > 0; premium++)
                {
                    CollectionCard? collectionCard = data.GetCard(new CardDefinition(card.TemplateId, premium == 1));
                    int owned = GetOwnedInstanceCount(collectionCard);
                    int take = Math.Min(remaining, owned);
                    for (int n = 0; n < take; n++)
                    {
                        if (deck.AddCard(collectionCard!, false))
                        {
                            added++;
                            remaining--;
                        }
                        else
                        {
                            break;
                        }
                    }
                    if (remaining <= 0)
                        break;
                }
                if (remaining > 0)
                {
                    missing += remaining;
                    if (missingNames.Count < 4)
                    {
                        string nm = GetCardName(card.TemplateId);
                        if (missingNames.Count == 0 || missingNames[missingNames.Count - 1] != nm)
                            missingNames.Add(nm);
                    }
                }
            }
            if (added == 0)
            {
                report("失败：未能向玩家牌库加入任何卡牌。");
                return false;
            }
            if (missing > 0)
            {
                string detail = missingNames.Count > 0 ? "缺少：" + string.Join("、", missingNames) + "。" : string.Empty;
                report($"失败：玩家牌库中缺少 {missing} 张所需卡牌（{added}/{expected} 张可加入），{detail}没有保存不完整的牌组。");
                return false;
            }

            try
            {
                var instanceIds = deck.GetInstanceCardList(true, true);
                SecretServicePlugin.Logger.LogInfo(
                    $"[RSS] SaveDeckToLibrary preflight instanceIds={instanceIds?.Count ?? -1}, total={deck.GetTotalCardCount(true, true)}.");
            }
            catch (Exception preflightEx)
            {
                SecretServicePlugin.Logger.LogWarning($"[RSS] SaveDeckToLibrary preflight failed: {preflightEx}");
                report($"保存到玩家牌库失败：无法建立牌组数据（{preflightEx.Message}）。");
                return false;
            }

            SecretServicePlugin.Logger.LogInfo($"[RSS] SaveDeckToLibrary cards added={added}.");

            ulong userId = 0;
            string userIdText = TryGetCurrentUserId();
            if (!ulong.TryParse(userIdText, out userId) || userId == 0)
            {
                report("失败：无法读取当前用户 ID。");
                return false;
            }
            var web = UnityGwentWSFasade.Instance?.WSFasade;
            if (web?.DeckService == null)
            {
                report("失败：游戏牌组服务尚未就绪，请稍后再试。");
                return false;
            }

            var allInstanceIds = deck.GetInstanceCardList(true, true);
            if (allInstanceIds == null)
            {
                report("失败：无法取得牌组中的卡牌实例。");
                return false;
            }

            var userDeck = new UserDeck(0UL, deckName, faction);
            userDeck.AbilityId = deck.AbilityId;
            userDeck.CurrentDeckForGame = false;
            userDeck.SerializeUserCards = true;
            userDeck.UserId = userId;
            var userCards = new Il2CppSystem.Collections.Generic.List<UserCard>();
            userDeck.UserCards = userCards;
            userDeck.Vanities = new Il2CppSystem.Collections.Generic.List<UserDeckVanity>();
            for (int i = 0; i < allInstanceIds.Count; i++)
            {
                ulong instanceId = allInstanceIds[i];
                if (instanceId == VirtualUserCards.TacticalAdvantage.Id)
                    continue;
                userCards.Add(new UserCard { Id = instanceId });
            }
            if (userDeck.UserCards.Count == 0)
            {
                report("失败：牌组中没有可提交的玩家卡牌实例。");
                return false;
            }

            var beforeDeckIds = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                var localDecks = online.Data.GetDeckList();
                if (localDecks != null)
                {
                    for (int i = 0; i < localDecks.Count; i++)
                        beforeDeckIds.Add(localDecks[i].Id.ToString(CultureInfo.InvariantCulture));
                }
            }
            catch
            {
                // The verification also accepts a matching new deck if the old
                // snapshot could not be read; this is only a de-duplication aid.
            }

            SecretServicePlugin.Logger.LogInfo(
                $"[RSS] SaveDeckToLibrary submitting userDeck cards={userDeck.UserCards.Count}, ability={userDeck.AbilityId}.");
            string token = TryGetAccessToken();
            if (string.IsNullOrWhiteSpace(token))
            {
                report("失败：未取得当前游戏会话的 access token。");
                return false;
            }
            web.DeckService.AddUserDeck(userDeck, userId, null, null);
            SecretServicePlugin.Logger.LogInfo("[RSS] SaveDeckToLibrary AddUserDeck call returned.");
            BeginSaveVerification(token, userIdText, deckName, beforeDeckIds, added, report);
            return true;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not save deck to player library: {ex}");
            report($"保存到玩家牌库失败：{ex.Message}");
            return false;
        }
    }

    private static void BeginSaveVerification(
        string token,
        string userId,
        string deckName,
        HashSet<string> beforeDeckIds,
        int added,
        Action<string> report)
    {
        Interlocked.Increment(ref _pendingSaveVerifications);
        _ = Task.Run(async () =>
        {
            try
            {
                using HttpClient client = IntelligenceImporter.CreateClient(token);
                string url =
                    $"https://gwent-deck.gog.com/users/{userId}/decks?" +
                    "_version=30&_data_version=111000&_data_version_token=DEV-local&build_region=Global";
                for (int attempt = 0; attempt < 15; attempt++)
                {
                    await Task.Delay(attempt == 0 ? 700 : 1000).ConfigureAwait(false);
                    try
                    {
                        string json = await IntelligenceImporter.GetStringAsync(client, url, "decks").ConfigureAwait(false);
                        if (TryFindNewDeck(json, deckName, beforeDeckIds))
                        {
                            SecretServicePlugin.Logger.LogInfo(
                                $"[RSS] SaveDeckToLibrary verified on server after {attempt + 1} check(s): {deckName}.");
                            report($"已保存到玩家牌库：{deckName}（{added} 张牌）。");
                            Interlocked.Exchange(ref _pendingCollectionReload, 1);
                            return;
                        }
                    }
                    catch (Exception ex)
                    {
                        if (attempt == 0)
                            SecretServicePlugin.Logger.LogWarning($"[RSS] SaveDeckToLibrary verification request: {ex.Message}");
                    }
                }
                SecretServicePlugin.Logger.LogWarning(
                    $"[RSS] SaveDeckToLibrary verification timed out for {deckName}.");
                report("保存请求已提交，但暂未确认到新牌组；请稍后到游戏牌组编辑器查看。");
            }
            catch (Exception ex)
            {
                SecretServicePlugin.Logger.LogWarning($"[RSS] SaveDeckToLibrary verification failed: {ex}");
                report($"保存结果确认失败：{ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _pendingSaveVerifications);
            }
        });
    }

    public static void PumpMainThreadRequests()
    {
        if (Interlocked.Exchange(ref _pendingCollectionReload, 0) == 0)
            return;
        try
        {
            if (TryGetOnlineCollection(out OnlineCollectionController online, out _))
                online.ReloadUserDecks();
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not reload player library: {ex.Message}");
        }
    }

    private static bool TryFindNewDeck(string json, string deckName, HashSet<string> beforeDeckIds)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return ScanForNewDeck(doc.RootElement, deckName, beforeDeckIds);
        }
        catch
        {
            return false;
        }
    }

    private static bool ScanForNewDeck(JsonElement element, string deckName, HashSet<string> beforeDeckIds)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            string? name = null;
            string? id = null;
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String &&
                    string.Equals(property.Name, "name", StringComparison.OrdinalIgnoreCase))
                    name = property.Value.GetString();
                else if (property.Value.ValueKind == JsonValueKind.Number &&
                         string.Equals(property.Name, "id", StringComparison.OrdinalIgnoreCase))
                    id = property.Value.GetRawText();
                else if (property.Value.ValueKind == JsonValueKind.String &&
                         string.Equals(property.Name, "id", StringComparison.OrdinalIgnoreCase))
                    id = property.Value.GetString();
            }
            if (string.Equals(name, deckName, StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(id) && !beforeDeckIds.Contains(id))
                return true;
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (ScanForNewDeck(property.Value, deckName, beforeDeckIds))
                    return true;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                if (ScanForNewDeck(item, deckName, beforeDeckIds))
                    return true;
            }
        }
        return false;
    }

    private static int GetOwnedInstanceCount(CollectionCard? card)
    {
        if (card == null)
            return 0;
        try
        {
            var instances = card.GetCollectionInstances();
            return instances?.Count ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private static CollectionCard? PickOwnedCard(CollectionData data, int templateId, bool preferPremium)
    {
        CollectionCard? normal = null;
        CollectionCard? premium = null;
        try { normal = data.GetCard(new CardDefinition(templateId, false)); } catch { }
        try { premium = data.GetCard(new CardDefinition(templateId, true)); } catch { }
        int normalCount = GetOwnedInstanceCount(normal);
        int premiumCount = GetOwnedInstanceCount(premium);
        if (preferPremium)
            return premiumCount > 0 ? premium : (normalCount > 0 ? normal : premium ?? normal);
        return normalCount > 0 ? normal : (premiumCount > 0 ? premium : normal ?? premium);
    }

    private static string BuildDeckName(CollectionData data, string leaderName)
    {
        string baseName = (leaderName ?? string.Empty).Trim();
        if (baseName.Length == 0)
            baseName = "领袖";

        int highest = 0;
        try
        {
            var decks = data.GetDeckList();
            if (decks != null)
            {
                string prefix = baseName + "_";
                for (int i = 0; i < decks.Count; i++)
                {
                    CollectionDeck deck = decks[i];
                    if (deck == null)
                        continue;
                    string name = string.IsNullOrWhiteSpace(deck.LocalizedName)
                        ? (deck.Name ?? string.Empty)
                        : deck.LocalizedName;
                    if (!name.StartsWith(prefix, StringComparison.Ordinal))
                        continue;
                    string tail = name.Substring(prefix.Length);
                    if (int.TryParse(tail, NumberStyles.None, CultureInfo.InvariantCulture, out int index) &&
                        index > highest)
                        highest = index;
                }
            }
        }
        catch
        {
            // Fall back to _1 if the existing deck list cannot be enumerated.
        }

        string suffix = "_" + (highest + 1).ToString(CultureInfo.InvariantCulture);
        if (baseName.Length + suffix.Length > 30)
            baseName = baseName.Substring(0, Math.Max(1, 30 - suffix.Length));
        return baseName + suffix;
    }
}
