using System.Collections.Concurrent;
using System.Globalization;
using GwentGameplay;
using GwentVisuals;
using UnityEngine;
using Player = GwentGameplay.Player;

namespace GwentRankSecretService;

internal enum ImportKind
{
    Full,
    Incremental,
    MatchEnd
}

internal sealed class SecretServiceController
{
    public static SecretServiceController Instance { get; } = new();

    private ServiceData _store = new();
    private readonly Dictionary<string, ServiceData> _accountStores = new(StringComparer.Ordinal);
    private ServiceData _currentAccountStore = new();
    private bool _storeLoaded;
    private string _storeAccountId = string.Empty;
    private Task<ImportOutcome>? _importTask;
    private ImportKind _importKind;
    private long _importGeneration;
    private bool _pendingMatchEndImport;
    private Task<OpponentProfile?>? _profileTask;
    private string _profileTaskOpponentId = string.Empty;
    private string _profileRequestedFor = string.Empty;
    private string _profileSeasonId = string.Empty;
    private string _profileFailedFor = string.Empty;
    private Task<Dictionary<string, string>>? _recentNamesTask;
    private bool _namePipelineActive;
    private bool _recentNamesAttemptedForSession;
    private readonly List<NameLookupQueueItem> _nameLookupQueue = new();
    private readonly HashSet<string> _nameLookupAttemptedSet = new(StringComparer.Ordinal);
    private long _nameLookupSequence;
    private Task<string?>? _nameLookupTask;
    private string _nameLookupOpponentId = string.Empty;
    private readonly ConcurrentQueue<string> _backgroundLogs = new();
    private long _nextUiAttempt;
    private long _nextGamePoll;
    private long _lastErrorLog;

    private bool _prevLeft;
    private bool _prevRight;
    private bool _prevEscape;
    private bool _prevHotkey;
    private nint _controllerPointer;
    private bool _promptShownForController;
    private bool _opponentSyncedForController;
    private bool _validMatchInProgressForController;
    private bool _matchEndImportQueuedForController;
    private bool _lastEnabled;

    private static readonly HashSet<EGameStateId> MatchStates = new()
    {
        EGameStateId.Mulligan,
        EGameStateId.RoundStart,
        EGameStateId.TurnStart,
        EGameStateId.NonSyncTurnStart,
        EGameStateId.Turn,
        EGameStateId.TurnEnd,
        EGameStateId.RoundEnd,
        EGameStateId.ClearBoard,
        EGameStateId.DrawCards
    };

    private sealed class NameLookupQueueItem
    {
        public string OpponentId = string.Empty;
        public int Priority;
        public long Sequence;
    }

    private SecretServiceController()
    {
    }

    public ServiceData Store
    {
        get
        {
            EnsureStoreLoaded();
            return _store;
        }
    }

    public bool IsImporting => _importTask != null;

    public int AccountCount => _accountStores.Count;

    private SecretServiceUi Ui => SecretServiceUi.Instance;

    private void EnsureStoreLoaded()
    {
        string userId = RuntimeBridge.TryGetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return;
        if (_storeLoaded && _storeAccountId == userId)
            return;

        bool switching = _storeLoaded && _storeAccountId.Length > 0 && _storeAccountId != userId;
        if (switching)
            StoreFile.SaveAccount(_storeAccountId, _currentAccountStore);

        _storeAccountId = userId;
        _storeLoaded = true;
        Dictionary<string, ServiceData> accounts = StoreFile.LoadAllAccounts(userId);
        _accountStores.Clear();
        foreach (KeyValuePair<string, ServiceData> pair in accounts)
        {
            NormalizeStore(pair.Value);
            _accountStores[pair.Key] = pair.Value;
        }
        if (!_accountStores.TryGetValue(userId, out ServiceData? current))
        {
            current = new ServiceData { OwnerUserId = userId };
            NormalizeStore(current);
            _accountStores[userId] = current;
        }
        _currentAccountStore = current;
        SessionLogFile.Initialize();
        if (switching)
            ResetForAccountSwitch();
        _store = AccountStoreMerger.Build(_accountStores, userId);
        _store.Logs = new List<LogEntry>();
        _nameLookupAttemptedSet.Clear();
        for (int i = 0; i < _store.NameLookupAttempted.Count; i++)
            _nameLookupAttemptedSet.Add(_store.NameLookupAttempted[i]);
        _nameLookupQueue.Clear();
        _nameLookupTask = null;
        _nameLookupOpponentId = string.Empty;
        _store.AddLog(switching
            ? "已切换到另一个游戏账号，本地情报已重新载入。"
            : "天梯情报处已就绪。");
        if (!_store.ImportedOnce)
            _store.AddLog("当前账号还没有导入过战绩，点击「导入全部」开始。");
        StoreFile.SaveAccount(userId, _currentAccountStore);
        _namePipelineActive = CountMissingNames() > 0;
        _recentNamesAttemptedForSession = false;
        SecretServicePlugin.Logger.LogInfo(
            $"[RSS] Store: {StoreFile.DataPath} (account {userId}, {_accountStores.Count} accounts, " +
            $"{_store.Opponents.Count} opponents combined).");

        if (switching && Ui.IsCreated)
        {
            Ui.ClearKnownDeckAlert();
            Ui.SetPanelVisible(false);
            Ui.RefreshAfterStoreCleared();
            Ui.UpdateLogText();
        }
    }

    private static void NormalizeStore(ServiceData store)
    {
        store.OwnerUserId ??= string.Empty;
        store.Opponents ??= new();
        store.ImportedGameIds ??= new();
        store.NameLookupAttempted ??= new();
        store.Logs ??= new();
        for (int i = 0; i < store.Opponents.Count; i++)
        {
            OpponentRecord o = store.Opponents[i];
            o.Profile ??= new OpponentProfile();
            o.Profile.FactionStats ??= new();
            o.Profile.FactionProgress ??= new();
            o.Decks ??= new();
            for (int j = 0; j < o.Decks.Count; j++)
            {
                SavedDeck d = o.Decks[j];
                d.Cards ??= new();
            }
        }
    }

    private void RebuildMergedView(List<LogEntry>? logs = null)
    {
        List<LogEntry> keepLogs = logs ?? _store.Logs;
        _store = AccountStoreMerger.Build(_accountStores, _storeAccountId);
        _store.Logs = keepLogs;
        _nameLookupAttemptedSet.Clear();
        for (int i = 0; i < _store.NameLookupAttempted.Count; i++)
            _nameLookupAttemptedSet.Add(_store.NameLookupAttempted[i]);
    }

    private bool ApplyProfileToAllAccounts(string opponentId, OpponentProfile profile)
    {
        bool changed = false;
        string username = (profile.Username ?? string.Empty).Trim();
        foreach (KeyValuePair<string, ServiceData> pair in _accountStores)
        {
            OpponentRecord? opponent = pair.Value.FindOpponent(opponentId);
            if (opponent == null)
                continue;
            opponent.Profile = profile;
            if (username.Length > 0)
                opponent.Name = username;
            StoreFile.SaveAccount(pair.Key, pair.Value);
            changed = true;
        }
        if (changed)
            RebuildMergedView();
        return changed;
    }

    private int ApplyNameToAllAccounts(string opponentId, string name, string source)
    {
        int updatedAccounts = 0;
        foreach (KeyValuePair<string, ServiceData> pair in _accountStores)
        {
            OpponentRecord? opponent = pair.Value.FindOpponent(opponentId);
            if (opponent == null || opponent.Name == name)
                continue;
            opponent.Name = name;
            StoreFile.SaveAccount(pair.Key, pair.Value);
            updatedAccounts++;
        }
        if (updatedAccounts > 0)
        {
            RebuildMergedView();
            _store.AddLog($"已通过{source}将对手昵称更新为 {name}。");
        }
        return updatedAccounts;
    }

    private void ResetForAccountSwitch()
    {
        _importTask = null;
        _importKind = ImportKind.Full;
        _pendingMatchEndImport = false;
        _profileTask = null;
        _profileTaskOpponentId = string.Empty;
        _profileRequestedFor = string.Empty;
        _profileSeasonId = string.Empty;
        _profileFailedFor = string.Empty;
        _recentNamesTask = null;
        _namePipelineActive = false;
        _recentNamesAttemptedForSession = false;
        _nameLookupQueue.Clear();
        _nameLookupAttemptedSet.Clear();
        _nameLookupTask = null;
        _nameLookupOpponentId = string.Empty;
        _backgroundLogs.Clear();
        _controllerPointer = 0;
        _promptShownForController = false;
        _opponentSyncedForController = false;
        _validMatchInProgressForController = false;
        _matchEndImportQueuedForController = false;
        _importGeneration++;
    }

    public void PostUpdate()
    {
        try
        {
            bool enabled = SecretServicePlugin.Enabled.Value;
            if (enabled != _lastEnabled)
            {
                _lastEnabled = enabled;
                if (!enabled)
                {
                    if (Ui.IsCreated)
                    {
                        Ui.ClearKnownDeckAlert();
                        Ui.SetPanelVisible(false);
                        Ui.SetOpenButtonVisible(false);
                    }
                    return;
                }
            }

            if (!enabled)
            {
                return;
            }

            if (!RuntimeBridge.IsGameReadyForIntelligence())
            {
                if (Ui.IsCreated)
                {
                    Ui.ClearKnownDeckAlert();
                    Ui.SetPanelVisible(false);
                    Ui.SetOpenButtonVisible(false);
                }
                return;
            }

            // 本地数据要等游戏加载和登录都完成后才加载；数据不按账号或赛季隔离。
            EnsureStoreLoaded();
            if (!EnsureUi())
            {
                return;
            }
            Ui.SetOpenButtonVisible(true);

            DrainBackgroundLogs();
            PollImportTask();
            TryStartPendingMatchEndImport();
            // Do not mutate the live account store while an import snapshot is
            // in flight; its result replaces that store when it completes.
            if (_importTask == null)
            {
                PollProfileTask();
                MaybeFetchSelectedProfile();
                PollNamePipelineTasks();
                MaybeAdvanceNamePipeline();
                PollNameLookupQueue();
            }
            RuntimeBridge.PumpMainThreadRequests();
            if (_importTask == null)
                PollMatchStateIfDue();
            Ui.Tick();
            Ui.UpdateOpenButtonAlert();

            bool focused = Win32Input.IsGameForeground();
            bool leftPressed = Win32Input.PollLeftMouse(ref _prevLeft, focused);
            bool rightPressed = Win32Input.PollRightMouse(ref _prevRight, focused);
            bool escapePressed = Win32Input.PollKey(KeyCode.Escape, ref _prevEscape, focused);
            bool hotkeyPressed = Win32Input.PollShortcut(SecretServicePlugin.OpenHotkey.Value, ref _prevHotkey, focused);

            if (hotkeyPressed)
            {
                if (Ui.PanelVisible)
                    Ui.SetPanelVisible(false);
                else
                    OpenIntelligencePanel(null);
            }

            if (escapePressed)
            {
                if (Ui.PanelVisible)
                {
                    if (!Ui.HandleEscape())
                        Ui.SetPanelVisible(false);
                }
            }

            if (!Win32Input.TryGetGameMousePosition(out Vector2 mouse))
                mouse = default;

            if (Ui.IsOpenButtonPressActive)
            {
                if (!focused)
                    Ui.CancelOpenButtonPress();
                else if (Win32Input.IsLeftMouseDown(focused))
                    Ui.UpdateOpenButtonDrag(mouse);
                else if (Ui.EndOpenButtonPress())
                {
                    if (Ui.PanelVisible)
                        Ui.SetPanelVisible(false);
                    else
                        OpenIntelligencePanel(null);
                }
            }
            else if (Ui.PanelVisible)
            {
                if (leftPressed)
                {
                    if (Ui.PointerOverOpenButton(mouse))
                        Ui.BeginOpenButtonPress(mouse);
                    else
                        Ui.HandleClick(mouse);
                }
                else if (rightPressed)
                {
                    Ui.HandleRightClick(mouse);
                }
            }
            else if (leftPressed && Ui.PointerOverOpenButton(mouse))
            {
                Ui.BeginOpenButtonPress(mouse);
            }
        }
        catch (Exception ex)
        {
            LogErrorThrottled($"PostUpdate failed: {ex}");
        }
    }

    private bool EnsureUi()
    {
        if (Ui.IsCreated)
            return true;
        long now = Environment.TickCount64;
        if (now < _nextUiAttempt)
            return false;
        _nextUiAttempt = now + 1000;

        try
        {
            if (GwentApp.Instance == null)
                return false;
            if (!Ui.EnsureCreated())
                return false;
            Ui.SetOpenButtonVisible(SecretServicePlugin.Enabled.Value);
            return true;
        }
        catch (Exception ex)
        {
            LogErrorThrottled($"UI creation failed: {ex}");
            return false;
        }
    }

    public void OpenIntelligencePanel(string? opponentId)
    {
        if (!SecretServicePlugin.Enabled.Value)
            return;
        if (!RuntimeBridge.IsGameReadyForIntelligence())
            return;
        if (!EnsureUi())
            return;
        if (!Ui.PanelVisible)
            Ui.SetPanelVisible(true);
        if (!string.IsNullOrEmpty(opponentId))
            Ui.SelectOpponentById(opponentId);
        Ui.ApplyPendingKnownDeckAlert();
    }

    private void PollImportTask()
    {
        Task<ImportOutcome>? task = _importTask;
        if (task == null || !task.IsCompleted)
            return;
        _importTask = null;
        ImportKind kind = _importKind;

        if (task.IsCanceled)
        {
            AppendLog("导入已取消。");
            return;
        }
        if (task.IsFaulted)
        {
            Exception? ex = task.Exception?.GetBaseException();
            AppendLog($"导入失败：{ex?.Message ?? "未知错误"}");
            return;
        }

        try
        {
            ImportOutcome outcome = task.Result;
            ServiceData previous = _store;
            ServiceData imported = outcome.Store;
            // Background progress messages belong to the live UI log, not to the
            // snapshot taken before the worker started.
            imported.Logs = previous.Logs;
            imported.OwnerUserId = _storeAccountId;
            if (kind == ImportKind.Full)
                imported.ImportedOnce = true;
            imported.UpdatedAtUtc = UtcDate.ToIso(DateTimeOffset.UtcNow);
            _currentAccountStore = imported;
            _accountStores[_storeAccountId] = imported;
            RebuildMergedView(previous.Logs);
            _profileRequestedFor = string.Empty;
            _profileSeasonId = string.Empty;
            _profileFailedFor = string.Empty;
            _namePipelineActive = CountMissingNames() > 0;
            _recentNamesAttemptedForSession = false;
            string importLabel = kind == ImportKind.MatchEnd
                ? "对局结束自动更新"
                : (kind == ImportKind.Full ? "导入完成" : "增量更新");
            _store.AddLog(
                $"{importLabel}：新增 {outcome.NewGames} 场对局、" +
                $"{outcome.NewOpponents} 位对手、{outcome.NewDecks} 套对手牌组。");
            StoreFile.SaveAccount(_storeAccountId, _currentAccountStore);
            Ui.RefreshAfterStoreChange();
            if (kind != ImportKind.MatchEnd)
                Ui.SelectLatestOpponent();
            Ui.UpdateLogText();
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogError("[RSS] Import result handling failed: " + ex);
            AppendLog($"导入结果处理失败：{ex.Message}");
        }
    }

    private void PollProfileTask()
    {
        Task<OpponentProfile?>? task = _profileTask;
        if (task == null || !task.IsCompleted)
            return;
        _profileTask = null;
        string opponentId = _profileTaskOpponentId;

        if (task.IsCanceled || task.IsFaulted)
        {
            Exception? ex = task.Exception?.GetBaseException();
            _profileFailedFor = opponentId;
            SecretServicePlugin.Logger.LogWarning(
                $"[RSS] Profile fetch failed for {opponentId}: {ex?.Message ?? "canceled"}");
            if (Ui.SelectedOpponentId == opponentId)
                Ui.RefreshAfterStoreChange();
            return;
        }

        OpponentProfile? profile = task.Result;
        if (profile == null)
        {
            _profileFailedFor = opponentId;
            if (Ui.SelectedOpponentId == opponentId)
                Ui.RefreshAfterStoreChange();
            return;
        }

        OpponentRecord? opponent = _store.FindOpponent(opponentId);
        if (opponent == null)
            return;
        if (!ApplyProfileToAllAccounts(opponentId, profile))
            return;
        _profileFailedFor = string.Empty;
        SecretServicePlugin.Logger.LogInfo(
            $"[RSS] Profile fetched for {opponentId}: score={profile.Score}, rank={profile.RankId}, games={profile.Games}.");
        if (Ui.SelectedOpponentId == opponentId)
            Ui.RefreshAfterStoreChange();
    }

    private static bool HasMissingName(OpponentRecord opponent)
    {
        return string.IsNullOrWhiteSpace(opponent.Name) &&
               string.IsNullOrWhiteSpace(opponent.Profile?.Username);
    }

    private int CountMissingNames()
    {
        int count = 0;
        for (int i = 0; i < _store.Opponents.Count; i++)
        {
            if (HasMissingName(_store.Opponents[i]))
                count++;
        }
        return count;
    }

    private int ApplyNameLookup(IReadOnlyDictionary<string, string> names, string source)
    {
        int applied = 0;
        var dirtyAccounts = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in names)
        {
            string incoming = (pair.Value ?? string.Empty).Trim();
            if (incoming.Length == 0)
                continue;
            bool changedForOpponent = false;
            foreach (KeyValuePair<string, ServiceData> account in _accountStores)
            {
                OpponentRecord? opponent = account.Value.FindOpponent(pair.Key);
                if (opponent == null || string.Equals(opponent.Name, incoming, StringComparison.Ordinal))
                    continue;
                opponent.Name = incoming;
                dirtyAccounts.Add(account.Key);
                changedForOpponent = true;
            }
            if (changedForOpponent)
                applied++;
        }
        if (applied > 0)
        {
            foreach (string accountId in dirtyAccounts)
                StoreFile.SaveAccount(accountId, _accountStores[accountId]);
            RebuildMergedView();
            _store.AddLog($"已通过{source}更新了 {applied} 位对手的昵称。");
            _store.UpdatedAtUtc = UtcDate.ToIso(DateTimeOffset.UtcNow);
            if (Ui.IsCreated)
            {
                Ui.RefreshAfterStoreChange();
                Ui.UpdateLogText();
            }
        }
        return applied;
    }

    private void MaybeAdvanceNamePipeline()
    {
        if (!_namePipelineActive || !_storeLoaded)
            return;
        if (_recentNamesTask != null)
            return;
        if (CountMissingNames() == 0)
        {
            _namePipelineActive = false;
            return;
        }
        if (!RuntimeBridge.TryGetSeason(out ImportContext context) ||
            string.IsNullOrWhiteSpace(context.Token) || context.SeasonId == 0)
            return;

        if (!_recentNamesAttemptedForSession)
        {
            _recentNamesAttemptedForSession = true;
            SecretServicePlugin.Logger.LogInfo("[RSS] Name lookup step 1: recent opponents.");
            string token = context.Token;
            string userId = context.UserId;
            _recentNamesTask = Task.Run(
                () => IntelligenceImporter.FetchRecentOpponentNamesAsync(token, userId));
            return;
        }

        // After the recent-5 lookup, queue the remaining missing names in the
        // first 20 list entries (default list order: last seen, newest first).
        EnqueueTopNameLookupTargets();
        _namePipelineActive = false;
        SecretServicePlugin.Logger.LogInfo("[RSS] Name lookup recent stage finished; top-20 queue prepared.");
    }

    private void PollNamePipelineTasks()
    {
        Task<Dictionary<string, string>>? recent = _recentNamesTask;
        if (recent != null && recent.IsCompleted)
        {
            _recentNamesTask = null;
            if (recent.IsFaulted || recent.IsCanceled)
            {
                SecretServicePlugin.Logger.LogWarning("[RSS] Recent opponent name lookup did not complete.");
            }
            else
            {
                ApplyNameLookup(recent.Result, "最近对手接口");
            }
        }

    }

    private void EnqueueNameLookupRange(
        IReadOnlyList<OpponentRecord> ordered, int start, int end, int priority)
    {
        if (!_storeLoaded)
            return;
        int from = Math.Max(0, start);
        int to = Math.Min(Math.Min(end, ordered.Count), ordered.Count);
        for (int i = from; i < to; i++)
        {
            OpponentRecord opponent = ordered[i];
            if (!HasMissingName(opponent) || _nameLookupAttemptedSet.Contains(opponent.Id))
                continue;

            NameLookupQueueItem? queued = null;
            for (int q = 0; q < _nameLookupQueue.Count; q++)
            {
                if (_nameLookupQueue[q].OpponentId == opponent.Id)
                {
                    queued = _nameLookupQueue[q];
                    break;
                }
            }
            if (queued != null)
            {
                if (priority < queued.Priority)
                    queued.Priority = priority;
                continue;
            }

            _nameLookupQueue.Add(new NameLookupQueueItem
            {
                OpponentId = opponent.Id,
                Priority = priority,
                Sequence = ++_nameLookupSequence
            });
        }
        _nameLookupQueue.Sort((a, b) =>
        {
            int p = a.Priority.CompareTo(b.Priority);
            return p != 0 ? p : a.Sequence.CompareTo(b.Sequence);
        });
    }

    /// <summary>
    /// Called by the opponent list when its visible page changes. The first
    /// 20 entries are high priority; later 20-entry blocks are fetched only
    /// when scrolled into view.
    /// </summary>
    public void RequestNameLookupRange(
        IReadOnlyList<OpponentRecord> ordered, int start, int end, bool highPriority)
    {
        EnqueueNameLookupRange(ordered, start, end, highPriority ? 0 : 1);
    }

    private void EnqueueTopNameLookupTargets()
    {
        if (!_storeLoaded || _store.Opponents.Count == 0)
            return;
        var ordered = new List<OpponentRecord>(_store.Opponents);
        ordered.Sort((a, b) => UtcDate.Compare(b.LastSeenUtc, a.LastSeenUtc));
        EnqueueNameLookupRange(ordered, 0, 20, 0);
    }

    private void PollNameLookupQueue()
    {
        Task<string?>? task = _nameLookupTask;
        if (task != null)
        {
            if (!task.IsCompleted)
                return;
            _nameLookupTask = null;
            string opponentId = _nameLookupOpponentId;
            _nameLookupOpponentId = string.Empty;
            if (!task.IsFaulted && !task.IsCanceled)
            {
                string? name = task.Result;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    int updated = ApplyNameToAllAccounts(opponentId, name.Trim(), "玩家资料接口");
                    if (updated > 0 && Ui.IsCreated)
                    {
                        Ui.RefreshAfterStoreChange();
                        Ui.UpdateLogText();
                    }
                }
            }
            else
            {
                SecretServicePlugin.Logger.LogWarning($"[RSS] Priority name lookup failed for {opponentId}.");
            }
        }

        if (_nameLookupTask != null || _recentNamesTask != null || _nameLookupQueue.Count == 0)
            return;
        if (!_storeLoaded ||
            !RuntimeBridge.TryGetSeason(out ImportContext context) ||
            string.IsNullOrWhiteSpace(context.Token) || context.SeasonId == 0)
            return;

        string seasonId = context.SeasonId.ToString(CultureInfo.InvariantCulture);
        while (_nameLookupQueue.Count > 0)
        {
            NameLookupQueueItem item = _nameLookupQueue[0];
            _nameLookupQueue.RemoveAt(0);
            OpponentRecord? opponent = _store.FindOpponent(item.OpponentId);
            if (opponent == null || !HasMissingName(opponent) ||
                _nameLookupAttemptedSet.Contains(opponent.Id))
                continue;

            // One attempt per opponent forever (no season key); mark before
            // sending so a crash/failure cannot cause an endless retry loop.
            _nameLookupAttemptedSet.Add(opponent.Id);
            _store.NameLookupAttempted.Add(opponent.Id);
            if (!_currentAccountStore.NameLookupAttempted.Contains(opponent.Id))
                _currentAccountStore.NameLookupAttempted.Add(opponent.Id);
            StoreFile.SaveAccount(_storeAccountId, _currentAccountStore);
            _nameLookupOpponentId = opponent.Id;
            string token = context.Token;
            _nameLookupTask = Task.Run(
                () => IntelligenceImporter.FetchOpponentNameAsync(token, seasonId, opponent.Id));
            SecretServicePlugin.Logger.LogInfo($"[RSS] Priority name lookup: {opponent.Id} (priority {item.Priority}).");
            return;
        }
    }

    private void MaybeFetchSelectedProfile()
    {
        if (_profileTask != null)
            return;
        string opponentId = Ui.SelectedOpponentId;
        if (string.IsNullOrEmpty(opponentId))
        {
            _profileRequestedFor = string.Empty;
            _profileSeasonId = string.Empty;
            return;
        }
        if (!RuntimeBridge.TryGetSeason(out ImportContext seasonContext) || seasonContext.SeasonId == 0)
            return;
        string seasonId = seasonContext.SeasonId.ToString(CultureInfo.InvariantCulture);
        if (_profileRequestedFor == opponentId && _profileSeasonId == seasonId)
            return;

        OpponentRecord? opponent = _store.FindOpponent(opponentId);
        if (opponent == null)
            return;
        string token = RuntimeBridge.TryGetAccessToken();
        if (string.IsNullOrWhiteSpace(seasonId) || string.IsNullOrWhiteSpace(token))
            return;

        _profileRequestedFor = opponentId;
        _profileSeasonId = seasonId;
        _profileFailedFor = string.Empty;
        _profileTaskOpponentId = opponentId;
        SecretServicePlugin.Logger.LogInfo($"[RSS] Fetching profile for selected opponent {opponentId}.");
        _profileTask = Task.Run(() => IntelligenceImporter.FetchOpponentProfileAsync(token, seasonId, opponentId));
        if (Ui.IsCreated)
            Ui.RefreshAfterStoreChange();
    }

    public bool IsProfileLoadingFor(string opponentId)
    {
        return _profileTask != null && !_profileTask.IsCompleted && _profileTaskOpponentId == opponentId;
    }

    public bool HasProfileFetchFailedFor(string opponentId)
    {
        return _profileFailedFor == opponentId;
    }

    public void StartImport()
    {
        bool full = !_store.ImportedOnce;
        StartImportInternal(full ? ImportKind.Full : ImportKind.Incremental);
    }

    private void StartImportInternal(ImportKind kind)
    {
        if (_importTask != null)
        {
            AppendLog("导入正在进行中，请稍候。");
            return;
        }

        if (!RuntimeBridge.TryGetCredentials(out string token, out string userId))
        {
            AppendLog("还没有取得当前游戏账号的登录会话，请确认已登录游戏。");
            return;
        }

        var context = new ImportContext
        {
            Token = token,
            UserId = userId
        };
        string startMessage = kind == ImportKind.Full
            ? "开始导入历史战绩…"
            : (kind == ImportKind.Incremental
                ? "开始读取新增战绩…"
                : "对局已结束，开始读取最近战绩…");
        AppendLog(startMessage);
        StoreFile.SaveAccount(_storeAccountId, _currentAccountStore);
        ServiceData snapshot = _currentAccountStore.Clone();
        _importKind = kind;
        string accountId = _storeAccountId;
        long generation = ++_importGeneration;
        Action<string> progress = message =>
        {
            // A result from an account that was switched away must never leak
            // into the newly loaded account's log.
            if (_storeAccountId == accountId && _importGeneration == generation)
                _backgroundLogs.Enqueue(message);
        };
        _importTask = Task.Run(() =>
        {
            if (kind == ImportKind.Full)
                return IntelligenceImporter.ImportAsync(snapshot, context, progress);
            if (kind == ImportKind.Incremental)
                return IntelligenceImporter.ImportIncrementalAsync(snapshot, context, progress);
            return IntelligenceImporter.ImportRecentPageAsync(snapshot, context, progress);
        });
        Ui.UpdateLogText();
    }

    private void TryStartPendingMatchEndImport()
    {
        if (!_pendingMatchEndImport || _importTask != null)
            return;
        if (!RuntimeBridge.TryGetCredentials(out _, out _))
            return;
        _pendingMatchEndImport = false;
        StartImportInternal(ImportKind.MatchEnd);
    }

    public void ClearAllIntelligence()
    {
        if (_importTask != null)
        {
            AppendLog("导入进行中，暂时不能清空本地情报。");
            return;
        }
        if (!StoreFile.ClearAllAccountFiles())
        {
            AppendLog("清空失败：有本地数据文件无法删除，请关闭可能占用文件的程序后重试。");
            return;
        }
        _importGeneration++;
        _profileRequestedFor = string.Empty;
        _profileSeasonId = string.Empty;
        _profileFailedFor = string.Empty;
        _profileTask = null;
        _profileTaskOpponentId = string.Empty;
        _recentNamesTask = null;
        _namePipelineActive = false;
        _recentNamesAttemptedForSession = false;
        _nameLookupQueue.Clear();
        _nameLookupAttemptedSet.Clear();
        _nameLookupTask = null;
        _nameLookupOpponentId = string.Empty;
        _pendingMatchEndImport = false;
        ServiceData previous = _store;
        _accountStores.Clear();
        var fresh = new ServiceData
        {
            Logs = previous.Logs,
            OwnerUserId = _storeAccountId
        };
        _currentAccountStore = fresh;
        _accountStores[_storeAccountId] = fresh;
        _store = fresh;
        _store.AddLog("已清空所有账号的本地情报。再次点击「导入全部」会重新导入当前账号可读取的历史战绩。");
        StoreFile.SaveAccount(_storeAccountId, _currentAccountStore);
        SecretServicePlugin.Logger.LogInfo("[RSS] Cleared all local intelligence data for all accounts.");
        Ui.RefreshAfterStoreCleared();
        Ui.UpdateLogText();
    }

    private void DrainBackgroundLogs()
    {
        bool changed = false;
        while (_backgroundLogs.TryDequeue(out string? message))
        {
            if (string.IsNullOrWhiteSpace(message))
                continue;
            _store.AddLog(message);
            changed = true;
        }
        if (changed)
        {
            Ui.UpdateLogText();
        }
    }

    public bool DeleteOpponentDeck(string opponentId, string deckId)
    {
        if (_importTask != null)
        {
            AppendLog("导入进行中，暂时不能修改牌组库。");
            return false;
        }
        OpponentRecord? opponent = _store.FindOpponent(opponentId);
        if (opponent == null)
            return false;
        SavedDeck? deck = null;
        for (int i = 0; i < opponent.Decks.Count; i++)
        {
            if (opponent.Decks[i].Id == deckId)
            {
                deck = opponent.Decks[i];
                break;
            }
        }
        if (deck == null)
            return false;
        string deckHash = deck.DeckHash;
        bool changed = false;
        foreach (KeyValuePair<string, ServiceData> pair in _accountStores)
        {
            OpponentRecord? accountOpponent = pair.Value.FindOpponent(opponentId);
            if (accountOpponent == null)
                continue;
            int removed = accountOpponent.Decks.RemoveAll(d =>
                d.Id == deckId || (!string.IsNullOrEmpty(deckHash) && d.DeckHash == deckHash));
            if (removed > 0)
            {
                StoreFile.SaveAccount(pair.Key, pair.Value);
                changed = true;
            }
        }
        if (!changed)
            return false;
        string displayName = DisplayName(opponent);
        int leaderTemplateId = deck.LeaderTemplateId;
        RebuildMergedView();
        _store.AddLog(
            $"已删除对手卡组：{displayName} · {RuntimeBridge.GetCardName(leaderTemplateId)}");
        Ui.UpdateLogText();
        return true;
    }

    public bool ImportPlayerDeck(string opponentId, SavedDeck snapshot)
    {
        if (_importTask != null)
        {
            AppendLog("导入进行中，暂时不能修改牌组库。");
            return false;
        }
        OpponentRecord? viewOpponent = _store.FindOpponent(opponentId);
        if (viewOpponent == null)
            return false;
        SavedDeck? existing = null;
        for (int i = 0; i < viewOpponent.Decks.Count; i++)
        {
            if (viewOpponent.Decks[i].Id == snapshot.Id || viewOpponent.Decks[i].DeckHash == snapshot.DeckHash)
            {
                existing = viewOpponent.Decks[i];
                break;
            }
        }
        if (existing != null)
        {
            _store.AddLog($"该对手的已保存卡组中已有相同牌组：{RuntimeBridge.GetCardName(existing.LeaderTemplateId)}。");
            Ui.UpdateLogText();
            return true;
        }

        snapshot.Source = "player_library";
        snapshot.FirstSeenUtc = UtcDate.ToIso(DateTimeOffset.UtcNow);
        snapshot.LastSeenUtc = snapshot.FirstSeenUtc;
        snapshot.TimesSeen = Math.Max(1, snapshot.TimesSeen);
        OpponentRecord? opponent = _currentAccountStore.FindOpponent(opponentId);
        if (opponent == null)
        {
            opponent = new OpponentRecord { Id = opponentId };
            _currentAccountStore.Opponents.Add(opponent);
        }
        opponent.Decks.Add(snapshot);
        StoreFile.SaveAccount(_storeAccountId, _currentAccountStore);
        RebuildMergedView();
        _store.AddLog(
            $"已手动添加：{snapshot.Name}（{FactionCatalog.Display(snapshot.Faction)} · " +
            $"{RuntimeBridge.GetCardName(snapshot.LeaderTemplateId)}）。");
        Ui.UpdateLogText();
        return true;
    }

    public void SaveDeckToPlayerLibrary(string opponentId, string deckId)
    {
        OpponentRecord? opponent = _store.FindOpponent(opponentId);
        if (opponent == null)
            return;
        SavedDeck? deck = null;
        for (int i = 0; i < opponent.Decks.Count; i++)
        {
            if (opponent.Decks[i].Id == deckId)
            {
                deck = opponent.Decks[i];
                break;
            }
        }
        if (deck == null)
            return;
        string opponentName = DisplayName(opponent);
        RuntimeBridge.TrySaveDeckToPlayerLibrary(deck, opponentName,
            message => _backgroundLogs.Enqueue(message));
    }

    public void AppendLog(string text)
    {
        _store.AddLog(text);
        if (Ui.IsCreated)
            Ui.UpdateLogText();
    }

    private static string DisplayName(OpponentRecord opponent)
    {
        if (!string.IsNullOrWhiteSpace(opponent.Name))
            return opponent.Name;
        if (!string.IsNullOrWhiteSpace(opponent.Profile?.Username))
            return opponent.Profile!.Username;
        return "对手 " + opponent.Id;
    }

    private void PollMatchStateIfDue()
    {
        long now = Environment.TickCount64;
        if (now < _nextGamePoll)
            return;
        _nextGamePoll = now + 200;

        try
        {
            var app = GwentApp.Instance;
            var currentGame = app?.CurrentGame;
            if (currentGame == null)
            {
                ResetMatchPointer();
                return;
            }
            var controller = currentGame.GameController;
            if (controller == null)
            {
                ResetMatchPointer();
                return;
            }

            nint pointer = controller.Pointer;
            if (pointer != _controllerPointer)
            {
                _controllerPointer = pointer;
                _promptShownForController = false;
                _opponentSyncedForController = false;
                _validMatchInProgressForController = false;
                _matchEndImportQueuedForController = false;
                Ui.ClearKnownDeckAlert();
                SecretServicePlugin.Logger.LogInfo("[RSS] New GameController detected.");
            }

            EGameStateId state = EGameStateId.Invalid;
            try
            {
                var stateMachine = controller.StateMachine;
                if (stateMachine != null)
                    state = stateMachine.CurrentStateID;
            }
            catch
            {
                // State unavailable; do not prompt.
            }

            if (state == EGameStateId.Results)
            {
                Ui.ClearKnownDeckAlert();
                if (_validMatchInProgressForController && !_matchEndImportQueuedForController)
                {
                    _matchEndImportQueuedForController = true;
                    _pendingMatchEndImport = true;
                    SecretServicePlugin.Logger.LogInfo(
                        $"[RSS] Valid match ended; queued recent-games update for account {_storeAccountId}.");
                }
                return;
            }

            if (!MatchStates.Contains(state))
            {
                Ui.ClearKnownDeckAlert();
                return;
            }

            if (!currentGame.IsMultiplayer)
                return;

            EBattleType battleType = EBattleType.Unknown;
            try
            {
                battleType = currentGame.Settings?.BattleType ?? EBattleType.Unknown;
            }
            catch
            {
                // Settings can be unavailable for a frame during scene transitions.
            }
            if (!IsTargetBattleType(battleType))
            {
                Ui.ClearKnownDeckAlert();
                return;
            }

            _validMatchInProgressForController = true;
            var playerManager = controller.PlayerManager;
            if (playerManager == null)
                return;
            var players = playerManager.Players;
            if (players == null || players.Length < 2)
                return;
            EPlayerId localId = playerManager.LocalUserId;
            if (localId == EPlayerId.Undefined && playerManager.LocalUser != null)
                localId = playerManager.LocalUser.Id;

            Player? opponent = null;
            for (int i = 0; i < players.Length; i++)
            {
                Player? p = players[i];
                if (p != null && p.Id != localId)
                {
                    opponent = p;
                    break;
                }
            }
            if (opponent == null)
                return;
            var info = opponent.Info;
            ulong serviceId = info?.ServiceId ?? 0;
            if (serviceId == 0)
                return;

            int leaderId = ReadOpponentLeaderId(opponent);
            if (leaderId == 0)
                return;

            string opponentId = serviceId.ToString(CultureInfo.InvariantCulture);
            if (!_opponentSyncedForController)
            {
                _opponentSyncedForController = true;
                string opponentName = string.Empty;
                try
                {
                    opponentName = (info?.Name ?? string.Empty).Trim();
                }
                catch
                {
                    // Player info can be briefly unavailable.
                }

                OpponentRecord? accountRecord = _currentAccountStore.FindOpponent(opponentId);
                if (accountRecord == null)
                {
                    accountRecord = new OpponentRecord
                    {
                        Id = opponentId,
                        Name = opponentName,
                        FirstSeenUtc = UtcDate.ToIso(DateTimeOffset.UtcNow),
                        LastSeenUtc = UtcDate.ToIso(DateTimeOffset.UtcNow),
                        LastFaction = ReadOpponentLeaderFaction(opponent),
                        LastLeaderTemplateId = leaderId
                    };
                    _currentAccountStore.Opponents.Add(accountRecord);
                    StoreFile.SaveAccount(_storeAccountId, _currentAccountStore);
                    RebuildMergedView();
                    _store.AddLog(
                        $"发现新对手：{DisplayName(_store.FindOpponent(opponentId) ?? accountRecord)}，已新增对手记录；对局结束后会自动更新最近战绩。");
                    SecretServicePlugin.Logger.LogInfo(
                        $"[RSS] New opponent from valid match: {opponentId}, leader {leaderId}.");
                }
                else if (opponentName.Length > 0 &&
                         !string.Equals(accountRecord.Name, opponentName, StringComparison.Ordinal))
                {
                    ApplyNameToAllAccounts(opponentId, opponentName, "对局资料");
                }

                Ui.SelectOpponentById(opponentId);
                SecretServicePlugin.Logger.LogInfo(
                    $"[RSS] Match opponent selected: {opponentId}, battleType={battleType}, leader={leaderId}.");
            }

            OpponentRecord? record = _store.FindOpponent(opponentId);
            if (record == null || record.Decks.Count == 0 ||
                _promptShownForController || Ui.PanelVisible || !SecretServicePlugin.KnownOpponentPrompt.Value)
                return;

            int matchingDecks = 0;
            for (int i = 0; i < record.Decks.Count; i++)
            {
                if (record.Decks[i].LeaderTemplateId == leaderId)
                    matchingDecks++;
            }
            if (matchingDecks == 0)
                return;

            _promptShownForController = true;
            Ui.ShowKnownDeckAlert(record, leaderId, matchingDecks);
            AppendLog(
                $"遇到已记录的对手：{DisplayName(record)} · 当前领袖 {RuntimeBridge.GetCardName(leaderId)} · " +
                $"有 {matchingDecks} 套同领袖的历史卡组，点击「情报处有记录」查看。");
            SecretServicePlugin.Logger.LogInfo(
                $"[RSS] Suspected known deck: opponent {serviceId}, leader {leaderId}, " +
                $"matching decks {matchingDecks}; alert shown.");
        }
        catch (Exception ex)
        {
            LogErrorThrottled($"Match polling failed: {ex.Message}");
        }
    }

    private static int ReadOpponentLeaderId(Player opponent)
    {
        try
        {
            Card? leader = opponent.Leader;
            CardTemplate? template = leader?.Template;
            if (template != null && template.Id != 0)
                return template.Id;
        }
        catch
        {
            // Fall back to the battle deck settings below.
        }

        try
        {
            BattleDeck? battleDeck = opponent.Settings?.Deck;
            if (battleDeck != null)
            {
                CardDefinition leaderDefinition = battleDeck.LeaderAbility;
                if (leaderDefinition.TemplateId != 0)
                    return leaderDefinition.TemplateId;
            }
        }
        catch
        {
            // Leader data is not available yet; retry on a later poll.
        }
        return 0;
    }

    private static string ReadOpponentLeaderFaction(Player opponent)
    {
        try
        {
            CardTemplate? template = opponent.Leader?.Template;
            if (template != null)
                return FactionCatalog.FromEnum(template.FactionId);
        }
        catch
        {
            // Faction is cosmetic for a freshly created opponent record.
        }
        return string.Empty;
    }

    private static bool IsTargetBattleType(EBattleType type)
    {
        return type == EBattleType.Quick ||
               type == EBattleType.Ranked ||
               type == EBattleType.Tournament ||
               type == EBattleType.Friend ||
               type == EBattleType.ProLadder ||
               type == EBattleType.OnlineTournament;
    }

    private void ResetMatchPointer()
    {
        if (_controllerPointer != 0)
        {
            _controllerPointer = 0;
            _promptShownForController = false;
            _opponentSyncedForController = false;
            if (Ui.IsCreated)
                Ui.ClearKnownDeckAlert();
        }
    }

    private void LogErrorThrottled(string message)
    {
        long now = Environment.TickCount64;
        if (now - _lastErrorLog < 10_000)
            return;
        _lastErrorLog = now;
        SecretServicePlugin.Logger.LogError("[RSS] " + message);
    }
}
