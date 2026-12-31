using System.Text.Json;

namespace GwentRankSecretService;

/// <summary>
/// Builds the shared in-memory library view from every local account store.
/// Account files remain the source of truth; this view is rebuilt after a
/// mutation or a load and is never written back to disk as one account.
/// </summary>
internal static class AccountStoreMerger
{
    public static ServiceData Build(
        IReadOnlyDictionary<string, ServiceData> accounts, string currentAccountId)
    {
        var result = new ServiceData { OwnerUserId = currentAccountId };
        var opponents = new Dictionary<string, OpponentRecord>(StringComparer.Ordinal);
        var namesAttempted = new HashSet<string>(StringComparer.Ordinal);
        string updatedAt = string.Empty;

        if (accounts.TryGetValue(currentAccountId, out ServiceData? current))
        {
            result.ImportedOnce = current.ImportedOnce;
            result.ImportedGameIds = new List<string>(current.ImportedGameIds);
        }

        foreach (KeyValuePair<string, ServiceData> pair in accounts)
        {
            ServiceData cloned = Clone(pair.Value);
            if (updatedAt.Length == 0 || UtcDate.Compare(cloned.UpdatedAtUtc, updatedAt) > 0)
                updatedAt = cloned.UpdatedAtUtc;
            for (int i = 0; i < cloned.NameLookupAttempted.Count; i++)
                namesAttempted.Add(cloned.NameLookupAttempted[i]);

            for (int i = 0; i < cloned.Opponents.Count; i++)
            {
                OpponentRecord source = cloned.Opponents[i];
                if (string.IsNullOrWhiteSpace(source.Id))
                    continue;
                if (!opponents.TryGetValue(source.Id, out OpponentRecord? target))
                {
                    opponents[source.Id] = source;
                    continue;
                }
                MergeOpponent(target, source);
            }
        }

        result.Opponents = new List<OpponentRecord>(opponents.Values);
        result.NameLookupAttempted = new List<string>(namesAttempted);
        result.UpdatedAtUtc = updatedAt;
        return result;
    }

    private static T Clone<T>(T value)
    {
        return JsonSerializer.Deserialize<T>(
            JsonSerializer.Serialize(value, StoreJson.Options), StoreJson.Options)!;
    }

    private static void MergeOpponent(OpponentRecord dst, OpponentRecord src)
    {
        bool srcLater = UtcDate.Compare(src.LastSeenUtc, dst.LastSeenUtc) > 0;
        if (srcLater)
        {
            dst.LastSeenUtc = src.LastSeenUtc;
            dst.LastFaction = src.LastFaction;
            dst.LastLeaderTemplateId = src.LastLeaderTemplateId;
            if (!string.IsNullOrWhiteSpace(src.Name))
                dst.Name = src.Name;
        }
        else if (string.IsNullOrWhiteSpace(dst.Name) && !string.IsNullOrWhiteSpace(src.Name))
        {
            dst.Name = src.Name;
        }

        if (string.IsNullOrWhiteSpace(dst.FirstSeenUtc) ||
            (!string.IsNullOrWhiteSpace(src.FirstSeenUtc) &&
             UtcDate.Compare(src.FirstSeenUtc, dst.FirstSeenUtc) < 0))
            dst.FirstSeenUtc = src.FirstSeenUtc;

        dst.Encounters += src.Encounters;

        if (UtcDate.Compare(src.Profile.FetchedAtUtc, dst.Profile.FetchedAtUtc) > 0)
            dst.Profile = src.Profile;
        if (!string.IsNullOrWhiteSpace(dst.Profile.Username))
            dst.Name = dst.Profile.Username;

        var decks = new Dictionary<string, SavedDeck>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < dst.Decks.Count; i++)
        {
            SavedDeck d = dst.Decks[i];
            decks[DeckKey(d)] = d;
        }
        for (int i = 0; i < src.Decks.Count; i++)
        {
            SavedDeck incoming = src.Decks[i];
            string key = DeckKey(incoming);
            if (!decks.TryGetValue(key, out SavedDeck? existing))
            {
                decks[key] = incoming;
                dst.Decks.Add(incoming);
                continue;
            }
            MergeDeck(existing, incoming);
        }
    }

    private static string DeckKey(SavedDeck deck)
    {
        return string.IsNullOrWhiteSpace(deck.DeckHash) ? deck.Id : deck.DeckHash;
    }

    private static void MergeDeck(SavedDeck dst, SavedDeck src)
    {
        bool srcLater = UtcDate.Compare(src.LastSeenUtc, dst.LastSeenUtc) > 0;
        if (string.IsNullOrWhiteSpace(dst.FirstSeenUtc) ||
            (!string.IsNullOrWhiteSpace(src.FirstSeenUtc) &&
             UtcDate.Compare(src.FirstSeenUtc, dst.FirstSeenUtc) < 0))
            dst.FirstSeenUtc = src.FirstSeenUtc;
        if (srcLater)
        {
            dst.LastSeenUtc = src.LastSeenUtc;
            if (src.LeaderTemplateId != 0)
                dst.LeaderTemplateId = src.LeaderTemplateId;
            if (src.StratagemTemplateId != 0)
                dst.StratagemTemplateId = src.StratagemTemplateId;
            if (src.AbilityId != 0)
                dst.AbilityId = src.AbilityId;
            if (src.ProvisionCost != 0)
                dst.ProvisionCost = src.ProvisionCost;
        }
        dst.TimesSeen += src.TimesSeen;
        if (string.IsNullOrWhiteSpace(dst.Name) && !string.IsNullOrWhiteSpace(src.Name))
            dst.Name = src.Name;
        if (dst.Source != "player_library" && src.Source == "player_library")
            dst.Source = "player_library";
    }
}
