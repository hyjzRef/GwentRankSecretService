using System.Collections.Generic;
using GwentGameplay;

namespace GwentRankSecretService;

internal sealed class OpponentCardSlot
{
    public ushort InstanceId;
    public CardDefinition Definition;
    public bool Known;
    public int Order;
    public int Provision;
}

internal sealed class OpponentDeckSnapshot
{
    public readonly List<OpponentCardSlot> Cards = new();
    public bool IsMultiplayer;
    public EFactionId OpponentFaction;
    public int LeaderProvision;
    public int LeaderTemplateId;

    public int Total => Cards.Count;

    public int UsedProvisions
    {
        get
        {
            int used = 0;
            for (int i = 0; i < Cards.Count; i++)
            {
                if (Cards[i].Known)
                    used += Cards[i].Provision;
            }
            return used;
        }
    }

    public int TotalProvisions => 150 + LeaderProvision;

    public int RemainingProvisions => TotalProvisions - UsedProvisions;

    public int KnownCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Cards.Count; i++)
            {
                if (Cards[i].Known)
                    count++;
            }
            return count;
        }
    }
}

