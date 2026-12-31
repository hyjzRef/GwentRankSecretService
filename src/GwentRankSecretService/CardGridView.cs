using System;
using System.Collections.Generic;
using GwentGameplay;
using GwentUnity;
using GwentVisuals;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace GwentRankSecretService;

internal sealed class CardGridView
{
    private const float CardNativeHeight = 1.6f;
    private const float RenderScale = 2f;
    private static readonly Color ClearColor = new(0.055f, 0.06f, 0.075f, 1f);

    private sealed class Entry
    {
        public CardView View = null!;
        public bool Known;
        public int TemplateId;
    }

    private readonly float _gridWidth;
    private readonly float _gridHeight;
    private readonly int _columns;
    private readonly int _visibleRows;
    private readonly int _layer;
    private readonly Dictionary<ushort, Entry> _entries = new();

    private OpponentDeckSnapshot? _deck;
    private CardGridLayout _layout;
    private float _scrollOffset;
    private float _maxScrollOffset;

    private GameObject? _cameraObject;
    private Camera? _camera;
    private RenderTexture? _renderTexture;
    private GameObject? _root;
    private bool _initialized;
    private bool _visible;
    private EFactionId _faction;
    private long _reapplyUntil;
    private long _nextReapply;

    public CardGridView(float gridWidth, float gridHeight, int columns = 5, int visibleRows = 5, int layer = 31)
    {
        _gridWidth = gridWidth;
        _gridHeight = gridHeight;
        _columns = Math.Max(1, columns);
        _visibleRows = Math.Max(1, visibleRows);
        _layer = layer;
    }

    public RenderTexture? Texture => _renderTexture;

    public float ScrollOffset => _scrollOffset;

    public float MaxScrollOffset => _maxScrollOffset;

    public bool EnsureInitialized()
    {
        if (_initialized)
            return true;

        try
        {
            _cameraObject = new GameObject("GwentDeckViewer_CardGridCamera");
            UnityEngine.Object.DontDestroyOnLoad(_cameraObject);
            _camera = Add<Camera>(_cameraObject);

            int textureWidth = Math.Max(1, (int)Math.Round(_gridWidth * RenderScale));
            int textureHeight = Math.Max(1, (int)Math.Round(_gridHeight * RenderScale));
            _renderTexture = new RenderTexture(textureWidth, textureHeight, 0, RenderTextureFormat.ARGB32);
            _renderTexture.Create();

            _camera.orthographic = true;
            _camera.orthographicSize = _gridHeight / 2f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = ClearColor;
            _camera.cullingMask = 1 << _layer;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 50f;
            _camera.targetTexture = _renderTexture;
            _camera.enabled = _visible;

            _cameraObject.transform.localPosition = new Vector3(0f, 0f, -3f);
            _cameraObject.transform.localRotation = Quaternion.identity;

            _root = new GameObject("GwentDeckViewer_CardGridRoot");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            _root.transform.localPosition = Vector3.zero;
            _root.transform.localRotation = Quaternion.identity;
            _root.layer = _layer;

            _initialized = true;
            return true;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogError($"Could not create card grid renderer: {ex}");
            Dispose();
            return false;
        }
    }

    public void SetVisible(bool visible)
    {
        _visible = visible;
        if (_camera != null)
            _camera.enabled = visible;
        if (_root != null)
            _root.SetActive(visible);

        if (visible && _entries.Count > 0)
        {
            long now = Environment.TickCount64;
            _reapplyUntil = now + 3000;
            _nextReapply = now + 200;
        }
    }

    public void Sync(OpponentDeckSnapshot? deck, CardManager? cardManager)
    {
        if (!EnsureInitialized())
            return;

        if (deck == null)
        {
            _deck = null;
            _scrollOffset = 0f;
            _maxScrollOffset = 0f;
            _layout = default;
            ClearViews();
            return;
        }

        _deck = deck;

        if (_faction != deck.OpponentFaction)
        {
            _faction = deck.OpponentFaction;
            ClearViews();
        }

        int count = deck.Cards.Count;
        CardGridLayout layout = CardGridLayout.Calculate(count, _gridWidth, _gridHeight, _columns, _visibleRows);
        _layout = layout;
        _maxScrollOffset = layout.MaxScroll;
        _scrollOffset = Mathf.Clamp(_scrollOffset, 0f, layout.MaxScroll);

        var seen = new HashSet<ushort>();
        for (int i = 0; i < count; i++)
        {
            OpponentCardSlot slot = deck.Cards[i];
            seen.Add(slot.InstanceId);
            int templateId = slot.Known ? slot.Definition.TemplateId : 0;

            if (!_entries.TryGetValue(slot.InstanceId, out Entry? entry) ||
                entry.Known != slot.Known || entry.TemplateId != templateId)
            {
                if (entry != null)
                    DestroyView(entry);

                CardView? view = CreateView(slot, cardManager);
                if (view == null)
                {
                    _entries.Remove(slot.InstanceId);
                    continue;
                }

                entry = new Entry
                {
                    View = view,
                    Known = slot.Known,
                    TemplateId = templateId
                };
                _entries[slot.InstanceId] = entry;
            }

            PositionView(entry.View, i, layout, _scrollOffset);
        }

        var stale = new List<ushort>();
        foreach (KeyValuePair<ushort, Entry> pair in _entries)
        {
            if (!seen.Contains(pair.Key))
                stale.Add(pair.Key);
        }

        for (int i = 0; i < stale.Count; i++)
        {
            if (_entries.TryGetValue(stale[i], out Entry? entry))
                DestroyView(entry);
            _entries.Remove(stale[i]);
        }

        long now = Environment.TickCount64;
        _reapplyUntil = now + 8000;
        _nextReapply = now + 200;
    }

    public void SetScrollOffset(float offset)
    {
        if (_deck == null)
            return;

        float clamped = Mathf.Clamp(offset, 0f, _maxScrollOffset);
        if (Mathf.Approximately(clamped, _scrollOffset))
            return;

        _scrollOffset = clamped;
        for (int i = 0; i < _deck.Cards.Count; i++)
        {
            OpponentCardSlot slot = _deck.Cards[i];
            if (_entries.TryGetValue(slot.InstanceId, out Entry? entry))
                PositionView(entry.View, i, _layout, _scrollOffset);
        }
    }

    /// <summary>Returns the known card template under a top-left grid coordinate, or 0.</summary>
    public int TemplateAtGridPoint(float x, float y)
    {
        if (_deck == null || _deck.Cards.Count == 0)
            return 0;
        for (int i = 0; i < _deck.Cards.Count; i++)
        {
            _layout.GetCardTopLeft(i, _scrollOffset, out float left, out float top);
            if (x < left || x > left + _layout.CellWidth ||
                y < top || y > top + _layout.CellHeight)
                continue;
            OpponentCardSlot slot = _deck.Cards[i];
            return slot.Known ? slot.Definition.TemplateId : 0;
        }
        return 0;
    }

    public void Tick()
    {
        if (!_initialized || !_visible || _entries.Count == 0)
            return;

        long now = Environment.TickCount64;
        if (now < _nextReapply)
            return;

        _nextReapply = now + 500;
        bool applyFlags = now <= _reapplyUntil;
        foreach (KeyValuePair<ushort, Entry> pair in _entries)
        {
            Entry entry = pair.Value;
            if (applyFlags && entry.Known)
                ApplyDisplayFlags(entry.View);
                SetLayerRecursively(entry.View.transform, _layer);
        }
    }

    public void Dispose()
    {
        ClearViews();

        if (_camera != null)
        {
            _camera.targetTexture = null;
            _camera.enabled = false;
        }

        if (_cameraObject != null)
        {
            UnityEngine.Object.Destroy(_cameraObject);
            _cameraObject = null;
        }

        if (_root != null)
        {
            UnityEngine.Object.Destroy(_root);
            _root = null;
        }

        if (_renderTexture != null)
        {
            _renderTexture.Release();
            UnityEngine.Object.Destroy(_renderTexture);
            _renderTexture = null;
        }

        _camera = null;
        _initialized = false;
    }

    private CardView? CreateView(OpponentCardSlot slot, CardManager? cardManager)
    {
        try
        {
            CardView? view = null;

            if (slot.Known)
            {
                Card? card = null;

                try
                {
                    // Build a clean card from the definition so the viewer shows the
                    // initial (base) power and no in-match status markers.
                    card = UICardHelpers.CreateCard(slot.Definition);
                }
                catch
                {
                    card = null;
                }

                if (card == null && cardManager != null)
                {
                    try
                    {
                        card = cardManager.GetCard(slot.InstanceId);
                    }
                    catch
                    {
                        card = null;
                    }
                }

                if (card != null)
                {
                    view = CardViewFactory.Instance.GetUICardView(
                        card,
                        EPremiumMode.Disabled,
                        _root!.transform,
                        ECardRenderingSize.MEDIUM,
                        ECardLoadSounds.NoSound,
                        false,
                        false,
                        false);

                    if (view != null)
                    {
                        HideStatusMarkers(view);
                        ApplyDisplayFlags(view);
                    }
                }
            }

            if (view == null)
            {
                view = CardViewFactory.Instance.GetEmptyCardBackOnlyCardView(
                    _root!.transform,
                    ECardRenderingSize.MEDIUM,
                    rotate: true);

                if (view != null)
                {
                    view.PremiumMode = EPremiumMode.Disabled;
                    view.CardBackComponent?.SetCardBack(_faction);
                    view.CardBackComponent?.ShowCardBack(true);
                    view.MarkDirty();
                    view.Flush();
                }
            }

            if (view == null)
                return null;

            view.gameObject.SetActive(true);
            view.transform.localPosition = Vector3.zero;
            view.transform.localScale = Vector3.one;
            SetLayerRecursively(view.transform, _layer);
            return view;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning(
                $"Could not create card view for instance {slot.InstanceId}: {ex.Message}");
            return null;
        }
    }

    private void PositionView(CardView view, int index, CardGridLayout layout, float scrollOffset)
    {
        if (view == null)
            return;

        layout.GetCardTopLeft(index, scrollOffset, out float left, out float top);
        float x = left + layout.CellWidth * 0.5f - _gridWidth * 0.5f;
        float y = _gridHeight * 0.5f - (top + layout.CellHeight * 0.5f);
        float scale = layout.CellHeight / CardNativeHeight;

        view.transform.localPosition = new Vector3(x, y, 0f);
        view.transform.localScale = new Vector3(scale, scale, scale);
    }

    private static void ApplyDisplayFlags(CardView view)
    {
        CardViewPowerComponent? power = view.PowerComponent;
        if (power != null)
        {
            power.SetShowProvisions(true);
            power.SetShowRarity(true);
        }

        view.MarkDirty();
        view.Flush();
    }

    private static void HideStatusMarkers(CardView view)
    {
        try
        {
            view.GetCardViewComponent<CardViewTokenComponent>()?.SetHidden(true);
        }
        catch
        {
            // Status tokens are optional visual extras.
        }

        try
        {
            view.GetCardViewComponent<CardViewAbilityComponent>()?
                .SetAbility(ECardViewAbility.Disabled);
        }
        catch
        {
            // The active-ability marker is optional.
        }
    }

    private void ClearViews()
    {
        foreach (KeyValuePair<ushort, Entry> pair in _entries)
            DestroyView(pair.Value);

        _entries.Clear();
    }

    private static void DestroyView(Entry entry)
    {
        if (entry.View != null)
            UnityEngine.Object.Destroy(entry.View.gameObject);
    }

    private static T Add<T>(GameObject go) where T : Component
    {
        return go.AddComponent(Il2CppType.From(typeof(T))).TryCast<T>()!;
    }

    private static void SetLayerRecursively(Transform transform, int layer)
    {
        transform.gameObject.layer = layer;
        for (int i = 0; i < transform.childCount; i++)
            SetLayerRecursively(transform.GetChild(i), layer);
    }
}
