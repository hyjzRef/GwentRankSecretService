using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using GwentGameplay;
using GwentVisuals;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GwentRankSecretService;

internal sealed class SecretServiceUi
{
    public static SecretServiceUi Instance { get; } = new();

    private const float PanelWidth = 960f;
    private const float PanelHeight = 1040f;
    private const float PanelLeft = 960f;
    private const float PanelTop = 20f;
    private const float DetailLeft = 16f;
    private const float MainTop = 264f;
    private const float MainHeight = 766f;
    private const float LeftWidth = 288f;
    private const float RightLeft = 316f;
    private const float RightWidth = 628f;
    private const float DeckFilterTop = 26f;
    private const float DeckViewportTop = 58f;
    private const float DeckViewportHeight = 414f;
    private const float DeckRowHeight = 30f;
    private const int DeckVisibleRows = 12;
    private const float LogTop = 480f;
    private const float OpponentRowHeight = 24f;
    private const int OpponentVisibleRows = 8;
    private const int NameLookupPageSize = 20;
    private const float ChoiceRowHeight = 24f;
    private const int ChoiceVisibleRows = 8;
    private const float PlayerRowHeight = 28f;
    private const int PlayerVisibleRows = 10;
    private const float OpenButtonCenterX = 1845f;
    private const float OpenButtonCenterY = 117f;
    private const float OpenButtonSize = 84f;
    private const float GridTop = 30f;
    private const float GridHeight = MainHeight - GridTop;
    private const float GridLeft = 107f;
    private const float GridWidth = RightWidth - GridLeft;
    private const string WinRateGreen = "#62E36C";
    private const string WinRateRed = "#FF6767";

    private static readonly Color ColorPanel = new(0.055f, 0.06f, 0.075f, 0.97f);
    private static readonly Color ColorPanelBorder = new(0.56f, 0.43f, 0.19f, 0.98f);
    private static readonly Color ColorFooterLine = new(0.56f, 0.43f, 0.19f, 0.45f);
    private static readonly Color ColorTitle = new(0.98f, 0.85f, 0.45f, 1f);
    private static readonly Color ColorText = new(0.93f, 0.91f, 0.84f, 1f);
    private static readonly Color ColorMuted = new(0.72f, 0.72f, 0.68f, 1f);
    private static readonly Color ColorDim = new(0.55f, 0.56f, 0.56f, 1f);
    private static readonly Color ColorClose = new(0.35f, 0.14f, 0.12f, 0.96f);
    private static readonly Color ColorCloseHover = new(0.58f, 0.21f, 0.16f, 0.99f);
    private static readonly Color ColorButton = new(0.20f, 0.17f, 0.11f, 0.98f);
    private static readonly Color ColorButtonHover = new(0.31f, 0.25f, 0.16f, 0.99f);
    private static readonly Color ColorField = new(0.10f, 0.115f, 0.145f, 0.98f);
    private static readonly Color ColorFieldHover = new(0.14f, 0.16f, 0.20f, 0.99f);
    private static readonly Color ColorPopup = new(0.04f, 0.045f, 0.055f, 0.995f);
    private static readonly Color ColorRow = new(0.09f, 0.10f, 0.12f, 0.98f);
    private static readonly Color ColorRowAlt = new(0.07f, 0.08f, 0.10f, 0.98f);
    private static readonly Color ColorSep = new(0.26f, 0.25f, 0.22f, 0.8f);
    private static readonly Color ColorWarning = new(1f, 0.75f, 0.45f, 1f);
    private static readonly Color ColorCardTooltipBackground = new(0.86f, 0.80f, 0.65f, 0.995f);
    private static readonly Color ColorCardTooltipText = new(0.16f, 0.09f, 0.05f, 1f);
    private static readonly Color ColorCardTooltipHeaderText = new(0.96f, 0.95f, 0.88f, 1f);
    private static readonly Color ColorCardTooltipCategoryText = new(0.82f, 0.80f, 0.74f, 1f);
    private const float CardTooltipWidth = 304f;
    private const float CardTooltipHeaderHeight = 132f;
    private const float CardTooltipBodyLeft = 14f;
    private const float CardTooltipBodyTop = 151f;
    private const float CardTooltipBodyWidth = 276f;

    private sealed class ButtonWidget
    {
        public RectTransform Rect = null!;
        public Image Background = null!;
        public TextMeshProUGUI Label = null!;
        public Color NormalColor;
        public Color HoverColor;
    }

    private sealed class RowWidget
    {
        public RectTransform Rect = null!;
        public Image Background = null!;
        public TextMeshProUGUI Text = null!;
    }

    private sealed class DetailFactionSlot
    {
        public GameObject Root = null!;
        public Image FactionIcon = null!;
        public Image CurrentIcon = null!;
        public TextMeshProUGUI CurrentText = null!;
        public Image PeakIcon = null!;
        public TextMeshProUGUI PeakText = null!;
        public Image GamesIcon = null!;
        public TextMeshProUGUI GamesText = null!;
        public TextMeshProUGUI WinRateText = null!;
    }

    private bool _created;
    private TMP_FontAsset? _font;
    private Texture2D? _roundButtonTexture;
    private Sprite? _roundButtonSprite;
    private Sprite? _alertRingSprite;
    private Sprite? _alertBadgeSprite;
    private RectTransform _canvasRect = null!;
    private GameObject _viewerRoot = null!;
    private GraphicRaycaster _graphicRaycaster = null!;
    private RectTransform _panelRect = null!;
    private readonly Dictionary<string, Sprite> _factionIcons = new();
    private Image? _openButtonAlertRing;
    private GameObject? _openButtonAlertBadge;
    private bool _openButtonAlertActive;
    private float _openButtonCenterX = OpenButtonCenterX;
    private float _openButtonCenterY = OpenButtonCenterY;
    private bool _openButtonPressActive;
    private bool _openButtonDragging;
    private Vector2 _openButtonPressCanvas;
    private float _openButtonPressCenterX;
    private float _openButtonPressCenterY;

    private ButtonWidget _openButton = null!;
    private ButtonWidget _closeButton = null!;
    private ButtonWidget _importButton = null!;
    private ButtonWidget _clearAllButton = null!;
    private TextMeshProUGUI _importNote = null!;
    private TextMeshProUGUI _importNoteLatest = null!;
    private TextMeshProUGUI _seasonText = null!;
    private TextMeshProUGUI _title = null!;

    private TextMeshProUGUI _detailName = null!;
    private ButtonWidget _searchField = null!;
    private TextMeshProUGUI _searchText = null!;
    private TextMeshProUGUI _detailScore = null!;
    private TextMeshProUGUI _detailRecord = null!;
    private TextMeshProUGUI _deckMetaText = null!;
    private readonly DetailFactionSlot[] _detailFactionSlots = new DetailFactionSlot[4];
    private Sprite? _statCurrentIcon;
    private Sprite? _statPeakIcon;
    private Sprite? _statMatchesIcon;

    private TextMeshProUGUI _deckPanelTitle = null!;
    private ButtonWidget _importPlayerDeckButton = null!;
    private TextMeshProUGUI _deckListText = null!;
    private RectTransform _deckListViewport = null!;
    private Image _deckScrollbarTrack = null!;
    private Image _deckScrollbarThumb = null!;
    private readonly RowWidget[] _deckRows = new RowWidget[DeckVisibleRows];
    private readonly List<SavedDeck> _visibleDecks = new();
    private TextMeshProUGUI _logTitle = null!;
    private TextMeshProUGUI _logText = null!;
    private RectTransform _logViewport = null!;
    private Image _logScrollbarTrack = null!;
    private Image _logScrollbarThumb = null!;
    private float _logScroll;
    private float _logMaxScroll;
    private float _logViewportHeight;
    private string _logLastRendered = string.Empty;
    private bool _logInitialized;
    private ScrollbarDragKind _scrollbarDragKind;
    private float _scrollbarDragOffset;

    private ButtonWidget _factionDropdown = null!;
    private RawImage _stratagemImage = null!;
    private CardGridView? _stratagemView;
    private RawImage _leaderImage = null!;
    private CardGridView? _leaderView;
    private GameObject _leaderRoot = null!;
    private RawImage _gridImage = null!;
    private CardGridView? _gridView;
    private TextMeshProUGUI _gridPlaceholder = null!;
    private GameObject _stratagemRoot = null!;
    private GameObject _gridRoot = null!;

    private RectTransform _opponentDropdownRoot = null!;
    private GameObject _opponentDropdownGo = null!;
    private TextMeshProUGUI _opponentDropdownInfo = null!;
    private TextMeshProUGUI _opponentHeaderName = null!;
    private TextMeshProUGUI _opponentHeaderSeen = null!;
    private TextMeshProUGUI _opponentHeaderEncounters = null!;
    private TextMeshProUGUI _opponentHeaderFaction = null!;
    private TextMeshProUGUI _opponentHeaderLeader = null!;
    private readonly RowWidget[] _opponentRows = new RowWidget[OpponentVisibleRows];
    private readonly List<OpponentRecord> _visibleOpponents = new();
    private bool _opponentDropdownOpen;
    private int _opponentDropdownScroll;
    private OpponentSortKey _opponentSortKey = OpponentSortKey.LastSeen;
    private bool _opponentSortDescending = true;
    private Image _opponentScrollbarTrack = null!;
    private Image _opponentScrollbarThumb = null!;

    private RectTransform _choiceRoot = null!;
    private GameObject _choiceGo = null!;
    private TextMeshProUGUI _choiceHeader = null!;
    private readonly RowWidget[] _choiceRows = new RowWidget[ChoiceVisibleRows];
    private readonly List<(string Id, string Label)> _choiceItems = new();
    private int _choiceScroll;
    private string _choiceKind = string.Empty;

    private RectTransform _deckContextRoot = null!;
    private GameObject _deckContextGo = null!;
    private ButtonWidget _contextDelete = null!;
    private ButtonWidget _contextSave = null!;
    private string _contextOpponentId = string.Empty;
    private string _contextDeckId = string.Empty;
    private int _contextRowSlot = -1;

    private RectTransform _playerPickerRoot = null!;
    private GameObject _playerPickerGo = null!;
    private TextMeshProUGUI _playerPickerHeader = null!;
    private TextMeshProUGUI _playerPickerHint = null!;
    private TextMeshProUGUI _playerPickerEmpty = null!;
    private readonly RowWidget[] _playerPickerRows = new RowWidget[PlayerVisibleRows];
    private readonly List<PlayerDeckOption> _playerDeckOptions = new();
    private int _playerPickerScroll;
    private ButtonWidget _playerPickerClose = null!;

    private string _knownAlertOpponentId = string.Empty;
    private int _knownAlertLeaderId;

    private bool _panelVisible;
    private string _selectedOpponentId = string.Empty;
    private string _deckFilterFaction = string.Empty;
    private string _selectedDeckId = string.Empty;
    private int _deckScroll;
    private bool _searchActive;
    private string _searchQuery = string.Empty;
    private string _imeComposition = string.Empty;
    private ButtonWidget _opponentSearchField = null!;
    private TextMeshProUGUI _opponentSearchText = null!;
    private float _gridScroll;
    private float _gridMaxScroll;
    private string _lastDisplayedDeckId = string.Empty;
    private GameObject _factionStatTooltipGo = null!;
    private RectTransform _factionStatTooltipRect = null!;
    private TextMeshProUGUI _factionStatTooltipText = null!;
    private string _factionStatTooltipShown = string.Empty;
    private GameObject _cardTooltipGo = null!;
    private RectTransform _cardTooltipRect = null!;
    private TextMeshProUGUI _cardTooltipTitle = null!;
    private TextMeshProUGUI _cardTooltipBody = null!;
    private Image _cardTooltipHeader = null!;
    private Image _cardTooltipFactionMark = null!;
    private TextMeshProUGUI _cardTooltipCategory = null!;
    private int _cardTooltipTemplateId;
    private float _cardTooltipHeight = 80f;
    private readonly Dictionary<int, string> _cardTooltipCache = new();

    private enum OpponentSortKey
    {
        LastSeen,
        Encounters
    }

    private enum ScrollbarDragKind
    {
        None,
        OpponentList,
        Log,
        DeckList
    }

    private SecretServiceUi()
    {
    }

    public bool IsCreated => _created;
    public bool PanelVisible => _panelVisible;
    public string SelectedOpponentId => _selectedOpponentId;

    private SecretServiceController Controller => SecretServiceController.Instance;
    private ServiceData Store => Controller.Store;

    public bool EnsureCreated()
    {
        if (_created)
            return true;
        try
        {
            if (!InitializeFont())
                return false;
            InitializeFactionIcons();
            CreateCanvasAndUi();
            _created = true;
            SecretServicePlugin.Logger.LogInfo("[RSS] Secret Service UI created.");
            RefreshAfterStoreChange();
            return true;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogError($"[RSS] Could not create UI: {ex}");
            return false;
        }
    }

    private bool InitializeFont()
    {
        TMP_FontAsset? font = null;
        try
        {
            var manager = Localization.Fonts.FontManager.Instance;
            if (manager != null)
            {
                var s = manager.GetStruct(Localization.Fonts.EFontPreset.TitleMedium, Localization.ELanguage.CN);
                if (s?.FontAsset != null)
                    font = s.FontAsset;
                if (font == null)
                {
                    s = manager.GetStruct(Localization.Fonts.EFontPreset.DefaultButton, Localization.ELanguage.CN);
                    if (s?.FontAsset != null)
                        font = s.FontAsset;
                }
            }
        }
        catch
        {
            // Fall back to finding a Chinese-capable UI font below.
        }
        if (font == null)
        {
            try
            {
                var texts = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>();
                for (int i = 0; i < texts.Count; i++)
                {
                    TextMeshProUGUI text = texts[i];
                    if (text == null || text.font == null)
                        continue;
                    if (text.font.HasCharacter('对', true) && text.font.HasCharacter('手', true) &&
                        text.font.HasCharacter('牌', true) && text.font.HasCharacter('组', true))
                    {
                        font = text.font;
                        break;
                    }
                }
            }
            catch
            {
                // Ignore.
            }
        }
        if (font == null)
        {
            try
            {
                font = TMP_Settings.defaultFontAsset;
            }
            catch
            {
                // Ignore.
            }
        }
        if (font == null)
        {
            SecretServicePlugin.Logger.LogDebug("[RSS] TMP font not ready yet.");
            return false;
        }
        _font = font;
        return true;
    }

    private void InitializeFactionIcons()
    {
        _statCurrentIcon = LoadEmbeddedSprite("stat_current.png");
        _statPeakIcon = LoadEmbeddedSprite("stat_peak.png");
        _statMatchesIcon = LoadEmbeddedSprite("stat_matches.png");
        AddFactionIcon("Monster", "faction_monsters.png");
        AddFactionIcon("Nilfgaard", "faction_nilfgaard.png");
        AddFactionIcon("NorthernKingdom", "faction_northernrealms.png");
        AddFactionIcon("Scoiatael", "faction_scoiatael.png");
        AddFactionIcon("Skellige", "faction_skellige.png");
        AddFactionIcon("Syndicate", "faction_syndicate.png");
    }

    private Sprite? GetFactionIcon(string key)
    {
        if (_factionIcons.TryGetValue(key, out Sprite? sprite) && sprite != null)
            return sprite;
        string? fileName = key switch
        {
            "Monster" => "faction_monsters.png",
            "Nilfgaard" => "faction_nilfgaard.png",
            "NorthernKingdom" => "faction_northernrealms.png",
            "Scoiatael" => "faction_scoiatael.png",
            "Skellige" => "faction_skellige.png",
            "Syndicate" => "faction_syndicate.png",
            _ => null
        };
        if (fileName == null)
            return null;
        sprite = LoadEmbeddedSprite(fileName);
        if (sprite != null)
            _factionIcons[key] = sprite;
        return sprite;
    }

    private void AddFactionIcon(string key, string fileName)
    {
        Sprite? sprite = LoadEmbeddedSprite(fileName);
        if (sprite != null)
            _factionIcons[key] = sprite;
    }

    private static Sprite? LoadEmbeddedSprite(string fileName)
    {
        try
        {
            Assembly assembly = typeof(SecretServiceUi).Assembly;
            string? resourceName = null;
            foreach (string candidate in assembly.GetManifestResourceNames())
            {
                if (candidate.EndsWith("Resources." + fileName, StringComparison.OrdinalIgnoreCase) ||
                    candidate.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase))
                {
                    resourceName = candidate;
                    break;
                }
            }
            if (resourceName == null)
                return null;
            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
                return null;
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = fileName
            };
            if (!ImageConversion.LoadImage(texture, memory.ToArray(), false))
            {
                UnityEngine.Object.Destroy(texture);
                return null;
            }
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            sprite.name = fileName;
            return sprite;
        }
        catch (Exception ex)
        {
            SecretServicePlugin.Logger.LogWarning($"[RSS] Could not load icon {fileName}: {ex.Message}");
            return null;
        }
    }

    private static GameObject CreateRectObject(string name, Transform parent)
    {
        var go = new GameObject(name, Il2CppType.From(typeof(RectTransform)));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static T Add<T>(GameObject go) where T : Component
    {
        return go.AddComponent(Il2CppType.From(typeof(T))).TryCast<T>()!;
    }

    private static void PlaceTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private Image CreateImage(string name, Transform parent, float x, float y, float width, float height, Color color)
    {
        GameObject go = CreateRectObject(name, parent);
        var image = Add<Image>(go);
        image.color = color;
        image.raycastTarget = false;
        PlaceTopLeft(image.rectTransform, x, y, width, height);
        return image;
    }

    private TextMeshProUGUI CreateText(
        string name, Transform parent, float x, float y, float width, float height,
        float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left,
        bool wordWrap = false, bool richText = false)
    {
        GameObject go = CreateRectObject(name, parent);
        var text = Add<TextMeshProUGUI>(go);
        try
        {
            text.preset = Localization.Fonts.EFontPreset.Default;
        }
        catch
        {
            // Style hint only.
        }
        if (_font != null)
            text.font = _font;
        text.enableVertexGradient = false;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.enableWordWrapping = wordWrap;
        text.OverflowMode = TextOverflowModes.Overflow;
        text.richText = richText;
        text.raycastTarget = false;
        text.text = string.Empty;
        PlaceTopLeft(text.rectTransform, x, y, width, height);
        return text;
    }

    private ButtonWidget CreateButton(
        string name, Transform parent, float x, float y, float width, float height,
        string label, Color normalColor, Color hoverColor, float fontSize = 15f)
    {
        Image bg = CreateImage(name + "Bg", parent, x, y, width, height, normalColor);
        TextMeshProUGUI text = CreateText(name + "Text", parent, x + 4f, y, width - 8f, height,
            fontSize, ColorText, TextAlignmentOptions.Center);
        text.text = label;
        return new ButtonWidget
        {
            Rect = bg.rectTransform,
            Background = bg,
            Label = text,
            NormalColor = normalColor,
            HoverColor = hoverColor
        };
    }

    private ButtonWidget CreateRoundButton(
        string name, Transform parent, float centerX, float centerY,
        float diameter, string label, float fontSize = 16f)
    {
        Sprite sprite = GetRoundButtonSprite();
        float x = centerX - diameter * 0.5f;
        float y = centerY - diameter * 0.5f;
        Image bg = CreateImage(name, parent, x, y, diameter, diameter, Color.white);
        bg.sprite = sprite;
        bg.type = Image.Type.Simple;
        bg.preserveAspect = true;
        TextMeshProUGUI text = CreateText(name + "Label", parent, x + 2f, y + 2f, diameter - 4f, diameter - 4f,
            fontSize, ColorText, TextAlignmentOptions.Center);
        text.text = label;
        return new ButtonWidget
        {
            Rect = bg.rectTransform,
            Background = bg,
            Label = text,
            NormalColor = Color.white,
            HoverColor = new Color(1f, 0.93f, 0.72f, 1f)
        };
    }

    private Sprite GetRoundButtonSprite()
    {
        if (_roundButtonSprite != null)
            return _roundButtonSprite;
        const int size = 128;
        const float radius = 62f;
        var pixels = new Color32[size * size];
        Color32 fill = new(38, 33, 26, 248);
        Color32 innerRim = new(92, 73, 42, 255);
        Color32 rim = new(180, 143, 78, 255);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f;
                float dy = y + 0.5f - size * 0.5f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(radius + 0.5f - distance);
                Color32 color = distance > radius - 2f ? rim : distance > radius - 7f ? innerRim : fill;
                color.a = (byte)(alpha * color.a);
                pixels[y * size + x] = color;
            }
        }
        _roundButtonTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        _roundButtonTexture.SetPixels32(pixels);
        _roundButtonTexture.Apply(false, false);
        _roundButtonSprite = Sprite.Create(_roundButtonTexture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f);
        return _roundButtonSprite;
    }

    private Sprite GetAlertRingSprite()
    {
        if (_alertRingSprite != null)
            return _alertRingSprite;
        const int size = 128;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f;
                float dy = y + 0.5f - size * 0.5f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(Mathf.Min(distance - 50f, 62f - distance));
                pixels[y * size + x] = new Color32(255, 222, 130, (byte)(alpha * 255));
            }
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        _alertRingSprite = Sprite.Create(texture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f);
        return _alertRingSprite;
    }

    private Sprite GetAlertBadgeSprite()
    {
        if (_alertBadgeSprite != null)
            return _alertBadgeSprite;
        const int size = 128;
        const float radius = 62f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f;
                float dy = y + 0.5f - size * 0.5f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(radius + 0.5f - distance);
                Color32 color = distance > radius - 7f
                    ? new Color32(255, 186, 132, 255)
                    : new Color32(184, 37, 30, 255);
                color.a = (byte)(alpha * color.a);
                pixels[y * size + x] = color;
            }
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        _alertBadgeSprite = Sprite.Create(texture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f);
        return _alertBadgeSprite;
    }

    private RowWidget CreateTextRow(
        string name, Transform parent, float y, float width, float height, float fontSize,
        bool alternate = false)
    {
        Image bg = CreateImage(name + "Bg", parent, 0f, y, width, height,
            alternate ? ColorRowAlt : ColorRow);
        TextMeshProUGUI text = CreateText(name + "Text", parent, 7f, y, width - 14f, height,
            fontSize, ColorText, TextAlignmentOptions.Left, false, true);
        return new RowWidget { Rect = bg.rectTransform, Background = bg, Text = text };
    }

    private void CreateCanvasAndUi()
    {
        GameObject canvasObject = new GameObject("GwentRankSecretService_Canvas", Il2CppType.From(typeof(RectTransform)));
        UnityEngine.Object.DontDestroyOnLoad(canvasObject);

        var canvas = Add<Canvas>(canvasObject);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 33000;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                                          AdditionalCanvasShaderChannels.TexCoord2 |
                                          AdditionalCanvasShaderChannels.Normal |
                                          AdditionalCanvasShaderChannels.Tangent;
        var scaler = Add<CanvasScaler>(canvasObject);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        // Expand (rather than crop) when the window is narrower than 16:9 so
        // the 1920x1080 panel stays fully on-screen.
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        _canvasRect = canvasObject.GetComponent<RectTransform>();
        _graphicRaycaster = Add<GraphicRaycaster>(canvasObject);

        GameObject viewerRoot = CreateRectObject("RS_ViewerRoot", canvasObject.transform);
        _viewerRoot = viewerRoot;
        Stretch(viewerRoot.GetComponent<RectTransform>());

        Image border = CreateImage("PanelBorder", viewerRoot.transform, PanelLeft - 2f, PanelTop - 2f,
            PanelWidth + 4f, PanelHeight + 4f, ColorPanelBorder);
        border.transform.SetAsFirstSibling();

        Image panel = CreateImage("Panel", viewerRoot.transform, PanelLeft, PanelTop, PanelWidth, PanelHeight, ColorPanel);
        _panelRect = panel.rectTransform;

        CreateHeaderArea();
        CreateDetailArea();
        CreateMainArea();
        CreateOverlayArea();

        // Full-screen modal dimmer. Gwent does not consume Unity's UGUI raycasts;
        // the actual click gate is CrimsonCursorEventGate, which only skips
        // Crimson cursor-event resolution while this viewer is visible.
        Image inputBlocker = CreateImage("InputBlocker", _viewerRoot.transform, 0f, 0f, 1920f, 1080f,
            new Color(0f, 0f, 0f, 0.38f));
        inputBlocker.raycastTarget = true;
        Stretch(inputBlocker.rectTransform);
        inputBlocker.transform.SetAsFirstSibling();

        try
        {
            float savedX = SecretServicePlugin.OpenButtonX.Value;
            float savedY = SecretServicePlugin.OpenButtonY.Value;
            if (float.IsFinite(savedX) && float.IsFinite(savedY))
            {
                _openButtonCenterX = savedX;
                _openButtonCenterY = savedY;
            }
        }
        catch
        {
        }
        ClampOpenButtonCenter();

        float alertSize = OpenButtonSize + 16f;
        Image alertRing = CreateImage("OpenButtonAlertRing", _canvasRect,
            _openButtonCenterX - alertSize * 0.5f, _openButtonCenterY - alertSize * 0.5f,
            alertSize, alertSize, new Color(1f, 0.82f, 0.35f, 0f));
        alertRing.sprite = GetAlertRingSprite();
        alertRing.type = Image.Type.Simple;
        alertRing.preserveAspect = true;
        alertRing.enabled = false;
        _openButtonAlertRing = alertRing;

        _openButton = CreateRoundButton("OpenButton", _canvasRect, _openButtonCenterX, _openButtonCenterY,
            OpenButtonSize, "情报处", 16f);

        const float badgeSize = 28f;
        Image alertBadge = CreateImage("OpenButtonAlertBadge", _canvasRect,
            _openButtonCenterX + 13f, _openButtonCenterY - 47f, badgeSize, badgeSize, Color.white);
        alertBadge.sprite = GetAlertBadgeSprite();
        alertBadge.type = Image.Type.Simple;
        alertBadge.preserveAspect = true;
        TextMeshProUGUI alertMark = CreateText("OpenButtonAlertMark", alertBadge.transform,
            0f, 0f, badgeSize, badgeSize, 17f, Color.white, TextAlignmentOptions.Center);
        alertMark.text = "!";
        _openButtonAlertBadge = alertBadge.gameObject;
        _openButtonAlertBadge.SetActive(false);

        // Keep the opponent name above the other detail widgets and overlays that
        // are created later in the same panel hierarchy.
        _detailName.transform.SetAsLastSibling();

        Image factionTooltip = CreateImage("FactionStatTooltip", _viewerRoot.transform, 0f, 0f, 210f, 26f,
            new Color(0.075f, 0.075f, 0.085f, 0.985f));
        _factionStatTooltipGo = factionTooltip.gameObject;
        _factionStatTooltipRect = factionTooltip.rectTransform;
        _factionStatTooltipText = CreateText("FactionStatTooltipText", factionTooltip.transform,
            8f, 3f, 194f, 20f, 12.5f, ColorText, TextAlignmentOptions.Left);
        _factionStatTooltipGo.transform.SetAsLastSibling();
        _factionStatTooltipGo.SetActive(false);

        Image cardTooltip = CreateImage("CardEffectTooltip", _viewerRoot.transform, 0f, 0f,
            CardTooltipWidth, 140f, ColorCardTooltipBackground);
        _cardTooltipGo = cardTooltip.gameObject;
        _cardTooltipRect = cardTooltip.rectTransform;

        _cardTooltipHeader = CreateImage("CardEffectTooltipHeader", cardTooltip.transform, 0f, 0f,
            CardTooltipWidth, CardTooltipHeaderHeight, new Color(0.12f, 0.10f, 0.16f, 0.995f));
        _cardTooltipFactionMark = CreateImage("CardEffectTooltipFactionMark", 
            _cardTooltipHeader.transform, 204f, 14f, 90f, 90f, new Color(1f, 1f, 1f, 0.10f));
        _cardTooltipFactionMark.preserveAspect = true;
        _cardTooltipFactionMark.enabled = false;
        CreateImage("CardEffectTooltipDivider", _cardTooltipHeader.transform, 0f,
            CardTooltipHeaderHeight - 3f, CardTooltipWidth, 2f,
            new Color(0.42f, 0.31f, 0.17f, 0.95f));

        _cardTooltipTitle = CreateText("CardEffectTooltipTitle", cardTooltip.transform,
            14f, 8f, 276f, 36f, 25f, ColorCardTooltipHeaderText, TextAlignmentOptions.Center);
        _cardTooltipCategory = CreateText("CardEffectTooltipCategory", cardTooltip.transform,
            14f, 54f, 276f, 24f, 17f, ColorCardTooltipCategoryText, TextAlignmentOptions.Center);
        _cardTooltipBody = CreateText("CardEffectTooltipBody", cardTooltip.transform,
            CardTooltipBodyLeft, CardTooltipBodyTop, CardTooltipBodyWidth, 40f, 18.5f,
            ColorCardTooltipText, TextAlignmentOptions.TopLeft, true, true);
        _cardTooltipBody.fontStyle = FontStyles.Normal;
        _cardTooltipBody.lineSpacing = 10f;
        _cardTooltipGo.transform.SetAsLastSibling();
        _cardTooltipGo.SetActive(false);

        _viewerRoot.SetActive(false);
        _graphicRaycaster.enabled = false;
    }

    private void CreateHeaderArea()
    {
        _title = CreateText("Title", _panelRect, 16f, 14f, 170f, 32f, 25f, ColorTitle);
        _title.text = "天梯情报处";
        TextMeshProUGUI subtitle = CreateText("Subtitle", _panelRect, 16f, 1f, 170f, 16f, 11.5f, ColorMuted);
        subtitle.text = "Rank Secret Service";

        // Make the English line exactly as wide as the Chinese title above it.
        float titleWidth = _title.GetPreferredValues(_title.text).x;
        float subtitleWidth = subtitle.GetPreferredValues(subtitle.text).x;
        if (titleWidth > 0f && subtitleWidth > 0f)
        {
            subtitle.fontSize *= titleWidth / subtitleWidth;
            subtitle.GetPreferredValues(subtitle.text);
        }

        _closeButton = CreateButton("CloseButton", _panelRect, PanelWidth - 44f, 6f, 32f, 30f,
            "X", ColorClose, ColorCloseHover, 17f);
        _importButton = CreateButton("ImportButton", _panelRect, 16f, 48f, 104f, 28f,
            "导入全部", ColorButton, ColorButtonHover, 14f);
        _clearAllButton = CreateButton("ClearAllButton", _panelRect, 424f, 48f, 104f, 28f,
            "清空全部", ColorClose, ColorCloseHover, 13f);
        _importNote = CreateText("ImportNote", _panelRect, 128f, 52f, 280f, 20f, 11.5f, ColorMuted);
        _importNote.text = "首次读取历史对局（最多 40 页）";
        _importNoteLatest = CreateText("ImportLatestNote", _panelRect, 128f, 83f, 330f, 20f, 11.5f,
            ColorMuted);
        _importNoteLatest.text = "有效对局结束后自动更新最近战绩";
        _seasonText = CreateText("SeasonText", _panelRect, 600f, 20f, 240f, 24f, 12.5f,
            ColorMuted, TextAlignmentOptions.Right);
        CreateImage("HeaderLine", _panelRect, 16f, 110f, 824f, 1f, ColorFooterLine);
    }

    private void CreateDetailArea()
    {
        _detailName = CreateText("DetailName", _panelRect, DetailLeft, 142f, 600f, 26f, 19f, ColorText);

        _searchField = CreateButton("SearchField", _panelRect, DetailLeft, 113f, 400f, 28f, string.Empty,
            ColorField, ColorFieldHover, 13f);
        _searchText = _searchField.Label;
        _searchText.alignment = TextAlignmentOptions.Left;
        _searchText.color = ColorMuted;
        _searchText.text = "选择对手 ▼";

        _opponentSearchField = CreateButton("OpponentSearchField", _panelRect, 424f, 113f, 400f, 28f,
            string.Empty, ColorField, ColorFieldHover, 13f);
        _opponentSearchText = _opponentSearchField.Label;
        _opponentSearchText.alignment = TextAlignmentOptions.Left;
        _opponentSearchText.color = ColorMuted;
        _opponentSearchText.text = "搜索对手昵称";

        _detailScore = CreateText("DetailScore", _panelRect, DetailLeft, 168f, 600f, 18f, 15f, ColorTitle);
        _detailRecord = CreateText("DetailRecord", _panelRect, DetailLeft, 187f, 600f, 20f, 15f, ColorText,
            TextAlignmentOptions.Left, false, true);

        for (int i = 0; i < 4; i++)
        {
            GameObject group = CreateRectObject("DetailFaction" + i, _panelRect);
            RectTransform groupRect = group.GetComponent<RectTransform>();
            PlaceTopLeft(groupRect, DetailLeft + (i % 2) * 466f, 208f + (i / 2) * 24f, 458f, 24f);
            var slot = new DetailFactionSlot();
            slot.Root = group;
            slot.FactionIcon = CreateImage("FactionIcon", group.transform, 0f, 0f, 22f, 22f, Color.white);
            slot.FactionIcon.preserveAspect = true;
            slot.CurrentIcon = CreateImage("CurrentIcon", group.transform, 28f, 3f, 15f, 15f, Color.white);
            slot.CurrentIcon.preserveAspect = true;
            slot.CurrentIcon.sprite = _statCurrentIcon;
            slot.CurrentText = CreateText("CurrentText", group.transform, 45f, 1f, 42f, 22f, 12.5f, ColorText);
            slot.PeakIcon = CreateImage("PeakIcon", group.transform, 90f, 3f, 15f, 15f, Color.white);
            slot.PeakIcon.preserveAspect = true;
            slot.PeakIcon.sprite = _statPeakIcon;
            slot.PeakText = CreateText("PeakText", group.transform, 107f, 1f, 42f, 22f, 12.5f, ColorText);
            slot.GamesIcon = CreateImage("GamesIcon", group.transform, 152f, 3f, 15f, 15f, Color.white);
            slot.GamesIcon.preserveAspect = true;
            slot.GamesIcon.sprite = _statMatchesIcon;
            slot.GamesText = CreateText("GamesText", group.transform, 169f, 1f, 30f, 22f, 12.5f, ColorText);
            slot.WinRateText = CreateText("WinRateText", group.transform, 201f, 1f, 50f, 22f, 12.5f,
                ColorText, TextAlignmentOptions.Left, false, true);
            _detailFactionSlots[i] = slot;
            group.SetActive(false);
        }

        CreateImage("DetailLine", _panelRect, 16f, 260f, PanelWidth - 32f, 1f, ColorFooterLine);
    }

    private void CreateMainArea()
    {
        GameObject left = CreateRectObject("LeftColumn", _panelRect);
        RectTransform leftRect = left.GetComponent<RectTransform>();
        PlaceTopLeft(leftRect, DetailLeft, MainTop, LeftWidth, MainHeight);

        _deckPanelTitle = CreateText("DeckPanelTitle", leftRect, 0f, 0f, 170f, 23f, 15f, ColorTitle);
        _deckPanelTitle.text = "对手卡组";
        _importPlayerDeckButton = CreateButton("ImportPlayerDeckButton", leftRect, 172f, -3f, 116f, 28f,
            "手动添加", ColorButton, ColorButtonHover, 12.5f);
        _factionDropdown = CreateButton("DeckFilterDropdown", leftRect, 0f, DeckFilterTop, LeftWidth, 28f,
            "筛选：无条件 ▼", ColorField, ColorFieldHover, 13f);
        _factionDropdown.Label.alignment = TextAlignmentOptions.Left;

        Image viewportBg = CreateImage("DeckListViewportBg", leftRect, 0f, DeckViewportTop, LeftWidth,
            DeckViewportHeight, new Color(0.035f, 0.04f, 0.05f, 0.72f));
        GameObject viewportGo = CreateRectObject("DeckListViewport", leftRect);
        _deckListViewport = viewportGo.GetComponent<RectTransform>();
        PlaceTopLeft(_deckListViewport, 0f, DeckViewportTop, LeftWidth, DeckViewportHeight);
        Add<RectMask2D>(viewportGo);

        for (int i = 0; i < DeckVisibleRows; i++)
        {
            Image bg = CreateImage("DeckRow" + i + "Bg", viewportGo.transform, 0f, i * DeckRowHeight,
                LeftWidth, DeckRowHeight, i % 2 == 1 ? ColorRowAlt : ColorRow);
            TextMeshProUGUI text = CreateText("DeckRow" + i + "Text", viewportGo.transform, 0f,
                i * DeckRowHeight, LeftWidth - 16f, DeckRowHeight, 12f, ColorText, TextAlignmentOptions.Left,
                false, true);
            var row = new RowWidget { Rect = bg.rectTransform, Background = bg, Text = text };
            row.Background.gameObject.SetActive(false);
            row.Text.gameObject.SetActive(false);
            _deckRows[i] = row;
        }
        _deckListText = CreateText("DeckListEmpty", viewportGo.transform, 12f, 80f, LeftWidth - 24f, 80f,
            13f, ColorMuted, TextAlignmentOptions.Center, true);
        _deckListText.text = "选择对手后显示其已保存的卡组。";
        _deckListText.gameObject.SetActive(true);
        _deckScrollbarTrack = CreateImage("DeckScrollTrack", leftRect, LeftWidth - 9f, DeckViewportTop, 8f,
            DeckViewportHeight, new Color(0.22f, 0.22f, 0.20f, 0.85f));
        _deckScrollbarThumb = CreateImage("DeckScrollThumb", leftRect, LeftWidth - 9f, DeckViewportTop, 8f,
            24f, new Color(0.88f, 0.72f, 0.36f, 0.96f));
        _deckScrollbarTrack.gameObject.SetActive(false);
        _deckScrollbarThumb.gameObject.SetActive(false);

        CreateImage("LogLine", leftRect, 0f, 475f, LeftWidth, 1f, ColorFooterLine);
        _logTitle = CreateText("LogTitle", leftRect, 0f, LogTop, 200f, 20f, 14f, ColorTitle);
        _logTitle.text = "日志";
        float logViewportTop = LogTop + 22f;
        _logViewportHeight = MainHeight - LogTop - 26f;
        GameObject logViewportGo = CreateRectObject("LogViewport", leftRect);
        _logViewport = logViewportGo.GetComponent<RectTransform>();
        PlaceTopLeft(_logViewport, 0f, logViewportTop, LeftWidth, _logViewportHeight);
        Add<RectMask2D>(logViewportGo);
        _logText = CreateText("LogText", logViewportGo.transform, 0f, 0f, LeftWidth - 16f, _logViewportHeight,
            11.5f, ColorText, TextAlignmentOptions.TopLeft, true);
        _logText.text = string.Empty;
        _logScrollbarTrack = CreateImage("LogScrollTrack", leftRect, LeftWidth - 9f, logViewportTop, 8f,
            _logViewportHeight, new Color(0.22f, 0.22f, 0.20f, 0.85f));
        _logScrollbarThumb = CreateImage("LogScrollThumb", leftRect, LeftWidth - 9f, logViewportTop, 8f, 24f,
            new Color(0.88f, 0.72f, 0.36f, 0.96f));
        _logScrollbarTrack.gameObject.SetActive(false);
        _logScrollbarThumb.gameObject.SetActive(false);

        GameObject right = CreateRectObject("RightColumn", _panelRect);
        RectTransform rightRect = right.GetComponent<RectTransform>();
        PlaceTopLeft(rightRect, RightLeft, MainTop, RightWidth, MainHeight);

        _deckMetaText = CreateText("DeckMetaText", rightRect, 0f, 2f, RightWidth, 23f, 11.5f, ColorMuted,
            TextAlignmentOptions.Left, false, true);
        _deckMetaText.text = string.Empty;

        CardGridLayout specialLayout = CardGridLayout.Calculate(25, GridWidth, GridHeight, 5, 5);
        float specialWidth = specialLayout.CellWidth;
        float specialHeight = specialLayout.CellHeight;
        float rowStep = specialHeight + CardGridLayout.Gap;
        float rowOffset = GridTop + specialLayout.VerticalOffset;

        // 领袖和先手优势卡使用和普通卡位完全相同的尺寸，分别对齐第 2、4 行。
        _leaderRoot = CreateRectObject("LeaderRow", rightRect);
        RectTransform leaderReact = _leaderRoot.GetComponent<RectTransform>();
        PlaceTopLeft(leaderReact, 0f, rowOffset + rowStep, specialWidth, specialHeight);
        GameObject leaderImageGo = CreateRectObject("LeaderImage", leaderReact);
        _leaderImage = Add<RawImage>(leaderImageGo);
        _leaderImage.raycastTarget = false;
        _leaderImage.color = Color.white;
        _leaderImage.enabled = false;
        PlaceTopLeft(_leaderImage.rectTransform, 0f, 0f, specialWidth, specialHeight);
        _leaderView = new CardGridView(specialWidth, specialHeight, 1, 1, 29);
        _leaderRoot.SetActive(false);

        _stratagemRoot = CreateRectObject("StratagemRow", rightRect);
        RectTransform stratReact = _stratagemRoot.GetComponent<RectTransform>();
        PlaceTopLeft(stratReact, 0f, rowOffset + rowStep * 3f, specialWidth, specialHeight);

        GameObject stratImageGo = CreateRectObject("StratagemImage", stratReact);
        _stratagemImage = Add<RawImage>(stratImageGo);
        _stratagemImage.raycastTarget = false;
        _stratagemImage.color = Color.white;
        _stratagemImage.enabled = false;
        PlaceTopLeft(_stratagemImage.rectTransform, 0f, 0f, specialWidth, specialHeight);
        _stratagemView = new CardGridView(specialWidth, specialHeight, 1, 1, 31);
        _stratagemRoot.SetActive(false);

        _gridRoot = CreateRectObject("CardGrid", rightRect);
        RectTransform gridRect = _gridRoot.GetComponent<RectTransform>();
        PlaceTopLeft(gridRect, GridLeft, GridTop, GridWidth, GridHeight);
        GameObject gridImageGo = CreateRectObject("CardGridImage", gridRect);
        _gridImage = Add<RawImage>(gridImageGo);
        _gridImage.raycastTarget = false;
        _gridImage.color = Color.white;
        _gridImage.enabled = false;
        Stretch(_gridImage.rectTransform);
        _gridView = new CardGridView(GridWidth, GridHeight, 5, 5, 30);
        _gridRoot.SetActive(false);

        _gridPlaceholder = CreateText("GridPlaceholder", rightRect, 0f, GridTop + 280f, RightWidth, 70f,
            18f, ColorMuted, TextAlignmentOptions.Center, true);
        _gridPlaceholder.text = string.Empty;
    }

    private void CreateOverlayArea()
    {
        Image dropdownBg = CreateImage("OpponentDropdown", _panelRect, 16f, 143f, 880f, 250f, ColorPopup);
        _opponentDropdownGo = dropdownBg.gameObject;
        _opponentDropdownRoot = dropdownBg.rectTransform;
        _opponentDropdownInfo = CreateText("Info", _opponentDropdownRoot, 10f, 3f, 830f, 20f, 12f, ColorTitle);
        _opponentDropdownInfo.text = "对手列表 · 排序：最近遇到（新→旧）";
        _opponentHeaderName = CreateText("HName", _opponentDropdownRoot, 10f, 26f, 260f, 20f, 12f, ColorMuted);
        _opponentHeaderName.text = "昵称";
        _opponentHeaderSeen = CreateText("HSeen", _opponentDropdownRoot, 280f, 26f, 210f, 20f, 12f, ColorMuted);
        _opponentHeaderSeen.text = "上次相遇时间";
        _opponentHeaderEncounters = CreateText("HCount", _opponentDropdownRoot, 500f, 26f, 70f, 20f, 12f, ColorMuted);
        _opponentHeaderEncounters.text = "次数";
        _opponentHeaderFaction = CreateText("HFaction", _opponentDropdownRoot, 576f, 26f, 110f, 20f, 12f, ColorMuted);
        _opponentHeaderFaction.text = "阵营";
        _opponentHeaderLeader = CreateText("HLeader", _opponentDropdownRoot, 691f, 26f, 154f, 20f, 12f, ColorMuted);
        _opponentHeaderLeader.text = "领袖";
        for (int i = 0; i < OpponentVisibleRows; i++)
        {
            _opponentRows[i] = CreateTextRow("OpponentRow" + i, _opponentDropdownRoot, 50f + i * OpponentRowHeight,
                850f, OpponentRowHeight, 12.5f, i % 2 == 1);
            _opponentRows[i].Background.gameObject.SetActive(false);
            _opponentRows[i].Text.gameObject.SetActive(false);
        }
        _opponentScrollbarTrack = CreateImage("OpponentScrollTrack", _opponentDropdownRoot,
            855f, 50f, 8f, OpponentVisibleRows * OpponentRowHeight,
            new Color(0.22f, 0.22f, 0.20f, 0.85f));
        _opponentScrollbarThumb = CreateImage("OpponentScrollThumb", _opponentDropdownRoot,
            855f, 50f, 8f, OpponentRowHeight, new Color(0.88f, 0.72f, 0.36f, 0.96f));
        _opponentScrollbarTrack.gameObject.SetActive(false);
        _opponentScrollbarThumb.gameObject.SetActive(false);
        _opponentDropdownGo.SetActive(false);

        Image choiceBg = CreateImage("ChoicePopup", _panelRect, 0f, 0f, 300f, 232f, ColorPopup);
        _choiceGo = choiceBg.gameObject;
        _choiceRoot = choiceBg.rectTransform;
        _choiceHeader = CreateText("ChoiceHeader", _choiceRoot, 10f, 3f, 280f, 23f, 13f, ColorTitle);
        for (int i = 0; i < ChoiceVisibleRows; i++)
        {
            _choiceRows[i] = CreateTextRow("ChoiceRow" + i, _choiceRoot, 30f + i * ChoiceRowHeight,
                300f, ChoiceRowHeight, 13f, i % 2 == 1);
            _choiceRows[i].Background.gameObject.SetActive(false);
            _choiceRows[i].Text.gameObject.SetActive(false);
        }
        _choiceGo.SetActive(false);

        Image contextBg = CreateImage("DeckContext", _panelRect, 0f, 0f, 240f, 30f, ColorPopup);
        _deckContextGo = contextBg.gameObject;
        _deckContextRoot = contextBg.rectTransform;
        _contextDelete = CreateButton("ContextDelete", _deckContextRoot, 2f, 2f, 68f, 26f, "删除",
            ColorClose, ColorCloseHover, 13f);
        _contextSave = CreateButton("ContextSave", _deckContextRoot, 72f, 2f, 164f, 26f, "保存到牌库",
            ColorButton, ColorButtonHover, 13f);
        _deckContextGo.SetActive(false);

        Image playerBg = CreateImage("PlayerDeckPicker", _panelRect, 35f, 250f, 890f, 520f, ColorPopup);
        _playerPickerGo = playerBg.gameObject;
        _playerPickerRoot = playerBg.rectTransform;
        _playerPickerHeader = CreateText("PickerHeader", _playerPickerRoot, 18f, 10f, 760f, 30f, 20f, ColorTitle);
        _playerPickerHeader.text = "手动添加";
        _playerPickerClose = CreateButton("PickerClose", _playerPickerRoot, 844f, 9f, 34f, 30f,
            "X", ColorClose, ColorCloseHover, 16f);
        _playerPickerHint = CreateText("PickerHint", _playerPickerRoot, 18f, 42f, 850f, 22f, 12f, ColorMuted);
        _playerPickerHint.text = "选择一副玩家牌组，把它作为当前对手的一份已保存卡组。";
        _playerPickerEmpty = CreateText("PickerEmpty", _playerPickerRoot, 18f, 100f, 850f, 60f, 16f,
            ColorMuted, TextAlignmentOptions.Center, true);
        for (int i = 0; i < PlayerVisibleRows; i++)
        {
            _playerPickerRows[i] = CreateTextRow("PickerRow" + i, _playerPickerRoot, 76f + i * PlayerRowHeight,
                850f, PlayerRowHeight, 13f, i % 2 == 1);
            _playerPickerRows[i].Background.gameObject.SetActive(false);
            _playerPickerRows[i].Text.gameObject.SetActive(false);
        }
        _playerPickerGo.SetActive(false);
    }

    private OpponentRecord? SelectedOpponent
    {
        get
        {
            if (string.IsNullOrEmpty(_selectedOpponentId))
                return null;
            return Store.FindOpponent(_selectedOpponentId);
        }
    }

    private SavedDeck? SelectedDeck
    {
        get
        {
            OpponentRecord? opponent = SelectedOpponent;
            if (opponent == null || string.IsNullOrEmpty(_selectedDeckId))
                return null;
            for (int i = 0; i < opponent.Decks.Count; i++)
            {
                SavedDeck d = opponent.Decks[i];
                if (d.Id == _selectedDeckId)
                    return d;
            }
            return null;
        }
    }

    private static SavedDeck? LatestDeck(OpponentRecord opponent)
    {
        SavedDeck? best = null;
        for (int i = 0; i < opponent.Decks.Count; i++)
        {
            SavedDeck d = opponent.Decks[i];
            if (best == null || UtcDate.Compare(d.LastSeenUtc, best.LastSeenUtc) > 0)
                best = d;
        }
        return best;
    }

    private static string DisplayOpponentName(OpponentRecord opponent)
    {
        if (!string.IsNullOrWhiteSpace(opponent.Name))
            return opponent.Name;
        if (!string.IsNullOrWhiteSpace(opponent.Profile?.Username))
            return opponent.Profile!.Username;
        return "对手 " + opponent.Id;
    }

    private string LeaderName(int templateId)
    {
        if (templateId <= 0)
            return "--";
        return RuntimeBridge.GetCardName(templateId);
    }

    private string ShortDate(string? iso)
    {
        if (!UtcDate.TryParse(iso, out DateTimeOffset dt))
            return "--";
        return dt.ToLocalTime().ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    private static string EscapeRich(string? value)
    {
        return (value ?? string.Empty).Replace('<', '‹').Replace('>', '›');
    }

    private static string Truncate(string? value, int max)
    {
        string s = value ?? string.Empty;
        if (s.Length <= max)
            return s;
        return s.Substring(0, Math.Max(0, max - 1)) + "…";
    }

    private static int WinRateInt(int wins, int games)
    {
        if (games <= 0)
            return 0;
        return (int)Math.Round(wins * 100.0 / games, MidpointRounding.AwayFromZero);
    }

    private static string WinRateMarkup(int wins, int games)
    {
        int rate = WinRateInt(wins, games);
        string text = rate.ToString(CultureInfo.InvariantCulture) + "%";
        if (games <= 0)
            return text;
        if (rate >= 70)
            return $"<color={WinRateRed}>{text}</color>";
        if (rate >= 60)
            return $"<color={WinRateGreen}>{text}</color>";
        return text;
    }

    public void SelectOpponentById(string id)
    {
        OpponentRecord? opponent = Store.FindOpponent(id);
        if (opponent == null)
            return;
        _selectedOpponentId = id;
        _opponentDropdownOpen = false;
        _searchActive = false;
        _searchQuery = string.Empty;
        _deckFilterFaction = string.Empty;
        _deckScroll = 0;
        _gridScroll = 0;
        _lastDisplayedDeckId = string.Empty;
        SavedDeck? latest = LatestDeck(opponent);
        _selectedDeckId = latest?.Id ?? string.Empty;
        CloseDeckContext();
        RefreshAfterStoreChange();
    }

    public void SelectLatestOpponent()
    {
        OpponentRecord? latest = null;
        for (int i = 0; i < Store.Opponents.Count; i++)
        {
            OpponentRecord opponent = Store.Opponents[i];
            if (latest == null || UtcDate.Compare(opponent.LastSeenUtc, latest.LastSeenUtc) > 0)
                latest = opponent;
        }
        if (latest == null)
        {
            ClearSelection();
            RefreshAfterStoreChange();
            return;
        }
        SelectOpponentById(latest.Id);
    }

    private void SelectOpponentLeaderDeck(string id, int leaderId)
    {
        OpponentRecord? opponent = Store.FindOpponent(id);
        if (opponent == null)
            return;
        _selectedOpponentId = id;
        _opponentDropdownOpen = false;
        _searchActive = false;
        _searchQuery = string.Empty;
        _deckFilterFaction = string.Empty;
        _deckScroll = 0;
        _gridScroll = 0;
        _lastDisplayedDeckId = string.Empty;

        SavedDeck? matching = null;
        for (int i = 0; i < opponent.Decks.Count; i++)
        {
            SavedDeck deck = opponent.Decks[i];
            if (deck.LeaderTemplateId != leaderId)
                continue;
            if (matching == null || UtcDate.Compare(deck.LastSeenUtc, matching.LastSeenUtc) > 0)
                matching = deck;
        }
        _selectedDeckId = matching?.Id ?? LatestDeck(opponent)?.Id ?? string.Empty;
        CloseDeckContext();
        RefreshAfterStoreChange();
        if (matching == null)
            return;

        RefreshVisibleDecks();
        int index = -1;
        for (int i = 0; i < _visibleDecks.Count; i++)
        {
            if (_visibleDecks[i].Id == matching.Id)
            {
                index = i;
                break;
            }
        }
        if (index >= 0)
        {
            int maxScroll = Math.Max(0, _visibleDecks.Count - DeckVisibleRows);
            _deckScroll = Mathf.Clamp(index - DeckVisibleRows / 2, 0, maxScroll);
            UpdateDeckList();
        }
    }

    private void NormalizeSelection()
    {
        OpponentRecord? opponent = SelectedOpponent;
        if (opponent == null)
        {
            ClearSelection();
            return;
        }
        if (opponent.Decks.Count == 0)
        {
            _selectedDeckId = string.Empty;
            _gridScroll = 0;
            _lastDisplayedDeckId = string.Empty;
            return;
        }

        string filter = FactionCatalog.Normalize(_deckFilterFaction);
        if (filter.Length > 0)
        {
            bool hasFaction = false;
            for (int i = 0; i < opponent.Decks.Count; i++)
            {
                if (FactionCatalog.Normalize(opponent.Decks[i].Faction) == filter)
                {
                    hasFaction = true;
                    break;
                }
            }
            if (!hasFaction)
                filter = string.Empty;
        }
        _deckFilterFaction = filter;
        SavedDeck? deck = SelectedDeck;
        if (deck != null && (filter.Length == 0 || FactionCatalog.Normalize(deck.Faction) == filter))
            return;

        SavedDeck? best = null;
        for (int i = 0; i < opponent.Decks.Count; i++)
        {
            SavedDeck d = opponent.Decks[i];
            if (filter.Length > 0 && FactionCatalog.Normalize(d.Faction) != filter)
                continue;
            if (best == null || UtcDate.Compare(d.LastSeenUtc, best.LastSeenUtc) > 0)
                best = d;
        }
        _selectedDeckId = best?.Id ?? string.Empty;
        _gridScroll = 0;
        _lastDisplayedDeckId = string.Empty;
    }

    private void ClearSelection()
    {
        _selectedOpponentId = string.Empty;
        _deckFilterFaction = string.Empty;
        _selectedDeckId = string.Empty;
        _deckScroll = 0;
        _gridScroll = 0;
        _lastDisplayedDeckId = string.Empty;
    }

    public void RefreshAfterStoreCleared()
    {
        if (!_created)
            return;
        CloseAllPopups();
        _scrollbarDragKind = ScrollbarDragKind.None;
        _searchActive = false;
        _searchQuery = string.Empty;
        _opponentDropdownOpen = false;
        ClearSelection();
        RefreshAfterStoreChange();
    }

    private void SelectDeckFilter(string faction)
    {
        _deckFilterFaction = FactionCatalog.Normalize(faction);
        _deckScroll = 0;
        _gridScroll = 0;
        _lastDisplayedDeckId = string.Empty;
        CloseDeckContext();
        RefreshAfterStoreChange();
    }

    private void SelectDeck(SavedDeck deck)
    {
        _selectedDeckId = deck.Id;
        _gridScroll = 0;
        _lastDisplayedDeckId = string.Empty;
        CloseDeckContext();
        RefreshAfterStoreChange();
    }

    public void RefreshAfterStoreChange()
    {
        if (!_created)
            return;
        NormalizeSelection();
        UpdateHeaderInfo();
        UpdateDetail();
        UpdateDeckList();
        UpdateCardArea();
        UpdateSearchField();
        UpdateLogText();
        if (_opponentDropdownOpen)
            UpdateOpponentDropdown();
        if (_choiceGo.activeSelf)
            UpdateChoiceRows();
        if (_playerPickerGo.activeSelf)
            UpdatePlayerPickerRows();
    }

    public void UpdateLogText()
    {
        if (!_created || _logText == null)
            return;
        List<LogEntry> logs = Store.Logs;
        var sb = new StringBuilder();
        for (int i = 0; i < logs.Count; i++)
        {
            LogEntry entry = logs[i];
            sb.Append('[').Append(entry.Time).Append("] ").Append(entry.Text).Append('\n');
        }
        string text = sb.ToString();
        bool changed = !_logInitialized || text != _logLastRendered;
        if (changed)
        {
            _logText.text = text;
            _logText.ForceMeshUpdate(true);
            float contentHeight = Mathf.Max(_logViewportHeight,
                _logText.GetPreferredValues(text, LeftWidth - 16f, 100000f).y + 4f);
            _logMaxScroll = Mathf.Max(0f, contentHeight - _logViewportHeight);
            // The text rect itself must cover the whole content. Otherwise TMP's
            // overflow/culling can drop the lower lines as soon as the text is
            // scrolled above its original 260px rect.
            _logText.rectTransform.sizeDelta = new Vector2(LeftWidth - 16f, contentHeight);
            _logLastRendered = text;
            _logInitialized = true;
            // A new log line always brings the view back to the newest entry.
            _logScroll = _logMaxScroll;
        }
        UpdateLogScrollVisual();
    }

    private void UpdateLogScrollVisual()
    {
        if (!_created || _logText == null)
            return;
        _logScroll = Mathf.Clamp(_logScroll, 0f, _logMaxScroll);
        _logText.rectTransform.anchoredPosition = new Vector2(0f, _logScroll);
        bool needBar = _logMaxScroll > 0.5f;
        if (_logScrollbarTrack != null)
            _logScrollbarTrack.gameObject.SetActive(needBar);
        if (_logScrollbarThumb != null)
        {
            _logScrollbarThumb.gameObject.SetActive(needBar);
            if (needBar)
            {
                float trackHeight = _logViewportHeight;
                float totalHeight = trackHeight + _logMaxScroll;
                float thumbHeight = Mathf.Max(22f, trackHeight * trackHeight / totalHeight);
                float maxTop = trackHeight - thumbHeight;
                float thumbTop = LogTop + 22f + maxTop * (_logScroll / _logMaxScroll);
                PlaceTopLeft(_logScrollbarThumb.rectTransform, LeftWidth - 9f, thumbTop, 8f, thumbHeight);
            }
        }
    }

    private string ImportButtonText()
    {
        if (Controller.IsImporting)
            return "导入中…";
        return Store.ImportedOnce ? "更新新增" : "导入全部";
    }

    private void UpdateHeaderInfo()
    {
        int opponents = Store.Opponents.Count;
        int decks = 0;
        for (int i = 0; i < Store.Opponents.Count; i++)
            decks += Store.Opponents[i].Decks.Count;

        int accounts = Controller.AccountCount;
        _seasonText.text = $"{accounts} 个账号  ·  {opponents} 位对手  ·  {decks} 套牌";
        bool fullImport = !Store.ImportedOnce;
        _importNote.text = fullImport ? "首次读取历史对局（最多 40 页）" : "读到已导入记录后停止翻页";
        _importNoteLatest.text = "有效对局结束后自动更新最近战绩";
        _importButton.Label.text = ImportButtonText();
        _clearAllButton.Label.text = "清空全部";
    }

    private void UpdateDetail()
    {
        OpponentRecord? opponent = SelectedOpponent;
        if (opponent == null)
        {
            _detailName.text = string.Empty;
            _detailScore.text = string.Empty;
            _detailRecord.text = string.Empty;
            for (int i = 0; i < _detailFactionSlots.Length; i++)
                _detailFactionSlots[i].Root.SetActive(false);
            return;
        }

        _detailName.text = DisplayOpponentName(opponent);
        _detailName.SetAllDirty();
        _detailName.ForceMeshUpdate(true);
        OpponentProfile? profile = opponent.Profile;
        if (profile == null || !profile.Available)
        {
            _detailScore.text = Controller.IsProfileLoadingFor(opponent.Id)
                ? "正在加载对手资料…"
                : Controller.HasProfileFetchFailedFor(opponent.Id) ? "对手资料获取失败" : string.Empty;
            _detailRecord.text = string.Empty;
            for (int i = 0; i < _detailFactionSlots.Length; i++)
                _detailFactionSlots[i].Root.SetActive(false);
            return;
        }

        if (profile.IsPro)
            _detailScore.text = $"分数 {profile.Score}    排名 {profile.Position}";
        else if (profile.RankId > 0)
            _detailScore.text = $"段位 {profile.RankId}段";
        else
            _detailScore.text = "段位 --";

        _detailRecord.text = $"战绩 {profile.Wins}W/{profile.Losses}L/{profile.Draws}D  " +
                             WinRateMarkup(profile.Wins, profile.Games);

        var ranking = new List<(string Faction, int Peak, int Index)>();
        for (int i = 0; i < FactionCatalog.Canonical.Length; i++)
        {
            string faction = FactionCatalog.Canonical[i];
            FactionProgressStat? progress = profile.FindFactionProgress(faction);
            ranking.Add((faction, progress?.PeakScore ?? 0, i));
        }
        ranking.Sort((a, b) =>
        {
            int cmp = b.Peak.CompareTo(a.Peak);
            return cmp != 0 ? cmp : a.Index.CompareTo(b.Index);
        });
        if (_statCurrentIcon == null)
            _statCurrentIcon = LoadEmbeddedSprite("stat_current.png");
        if (_statPeakIcon == null)
            _statPeakIcon = LoadEmbeddedSprite("stat_peak.png");
        if (_statMatchesIcon == null)
            _statMatchesIcon = LoadEmbeddedSprite("stat_matches.png");

        for (int i = 0; i < _detailFactionSlots.Length; i++)
        {
            DetailFactionSlot slot = _detailFactionSlots[i];
            slot.Root.SetActive(true);
            string faction = ranking[i].Faction;
            FactionGamesStat? stat = profile.FindFaction(faction);
            FactionProgressStat? progress = profile.FindFactionProgress(faction);
            int wins = stat?.Wins ?? 0;
            int games = stat?.Games ?? 0;
            Sprite? factionSprite = GetFactionIcon(faction);
            slot.FactionIcon.enabled = factionSprite != null;
            slot.FactionIcon.sprite = factionSprite;
            slot.CurrentIcon.enabled = _statCurrentIcon != null;
            slot.CurrentIcon.sprite = _statCurrentIcon;
            slot.CurrentText.text = (progress?.CurrentScore ?? 0).ToString(CultureInfo.InvariantCulture);
            slot.PeakIcon.enabled = _statPeakIcon != null;
            slot.PeakIcon.sprite = _statPeakIcon;
            slot.PeakText.text = (progress?.PeakScore ?? 0).ToString(CultureInfo.InvariantCulture);
            slot.GamesIcon.enabled = _statMatchesIcon != null;
            slot.GamesIcon.sprite = _statMatchesIcon;
            slot.GamesText.text = games.ToString(CultureInfo.InvariantCulture);
            slot.WinRateText.text = WinRateMarkup(wins, games);
        }
    }

    private void UpdateSearchField()
    {
        if (!_created || _searchText == null)
            return;
        _searchText.text = "选择对手 ▼";
        _searchText.color = ColorText;
        if (_searchActive)
        {
            _opponentSearchText.text = _searchQuery + _imeComposition + "|";
            _opponentSearchText.color = ColorText;
            _opponentSearchField.Background.color = ColorFieldHover;
        }
        else
        {
            _opponentSearchText.text = "搜索对手昵称";
            _opponentSearchText.color = ColorMuted;
            _opponentSearchField.Background.color = ColorField;
        }
    }

    private void RefreshVisibleDecks()
    {
        _visibleDecks.Clear();
        OpponentRecord? opponent = SelectedOpponent;
        if (opponent == null)
            return;
        for (int i = 0; i < opponent.Decks.Count; i++)
        {
            SavedDeck d = opponent.Decks[i];
            if (_deckFilterFaction.Length > 0 && FactionCatalog.Normalize(d.Faction) != _deckFilterFaction)
                continue;
            _visibleDecks.Add(d);
        }
        _visibleDecks.Sort((a, b) => UtcDate.Compare(b.LastSeenUtc, a.LastSeenUtc));
    }

    private void UpdateDeckList()
    {
        RefreshVisibleDecks();
        OpponentRecord? opponent = SelectedOpponent;
        _factionDropdown.Label.text = "筛选：" +
            (_deckFilterFaction.Length == 0 ? "无条件" : FactionCatalog.Display(_deckFilterFaction)) + " ▼";

        int maxScroll = Math.Max(0, _visibleDecks.Count - DeckVisibleRows);
        _deckScroll = Math.Clamp(_deckScroll, 0, maxScroll);
        bool showScrollbar = maxScroll > 0;
        _deckScrollbarTrack.gameObject.SetActive(showScrollbar);
        if (_deckScrollbarThumb != null)
        {
            _deckScrollbarThumb.gameObject.SetActive(showScrollbar);
            if (showScrollbar)
            {
                float thumbHeight = Math.Max(22f,
                    DeckViewportHeight * DeckVisibleRows / (float)_visibleDecks.Count);
                float thumbTop = DeckViewportTop +
                                 (DeckViewportHeight - thumbHeight) * _deckScroll / maxScroll;
                PlaceTopLeft(_deckScrollbarThumb.rectTransform, LeftWidth - 9f, thumbTop, 8f, thumbHeight);
            }
        }
        for (int i = 0; i < DeckVisibleRows; i++)
        {
            int index = _deckScroll + i;
            RowWidget row = _deckRows[i];
            if (index >= _visibleDecks.Count)
            {
                row.Background.gameObject.SetActive(false);
                row.Text.gameObject.SetActive(false);
                continue;
            }
            SavedDeck deck = _visibleDecks[index];
            row.Background.gameObject.SetActive(true);
            row.Text.gameObject.SetActive(true);
            bool manual = deck.Source == "player_library";
            row.Text.fontSize = manual ? 10.6f : 12f;
            string manualSuffix = manual ? "  [手动添加]" : string.Empty;
            row.Text.text =
                $"{EscapeRich(FactionCatalog.Display(FactionCatalog.Normalize(deck.Faction)))} · " +
                $"{EscapeRich(LeaderName(deck.LeaderTemplateId))}  ·  {ShortDate(deck.LastSeenUtc)}  ·  " +
                $"{deck.TimesSeen}次{manualSuffix}";
            row.Background.color = deck.Id == _selectedDeckId
                ? new Color(0.25f, 0.20f, 0.11f, 0.99f)
                : (i % 2 == 1 ? ColorRowAlt : ColorRow);
        }

        bool empty = _visibleDecks.Count == 0;
        _deckListText.gameObject.SetActive(empty);
        if (empty)
        {
            if (opponent == null)
                _deckListText.text = "选择对手后显示其已保存的卡组。";
            else if (opponent.Decks.Count == 0)
                _deckListText.text = "这个对手还没有已保存的卡组。";
            else
                _deckListText.text = "筛选条件下没有已保存的卡组。";
        }
    }

    private void UpdateCardArea()
    {
        OpponentRecord? opponent = SelectedOpponent;
        SavedDeck? deck = SelectedDeck;
        if (opponent == null || deck == null)
        {
            _gridRoot.SetActive(false);
            _leaderRoot.SetActive(false);
            _stratagemRoot.SetActive(false);
            _gridPlaceholder.text = opponent == null
                ? "请先选择对手"
                : (opponent.Decks.Count == 0
                    ? "这个对手还没有已保存的卡组。"
                    : "当前筛选条件下没有已保存的卡组。");
            _gridPlaceholder.gameObject.SetActive(true);
            _deckMetaText.text = string.Empty;
            _gridView?.SetVisible(false);
            _leaderView?.SetVisible(false);
            _stratagemView?.SetVisible(false);
            _lastDisplayedDeckId = string.Empty;
            _gridMaxScroll = 0f;
            return;
        }

        _gridPlaceholder.gameObject.SetActive(false);
        _gridRoot.SetActive(true);

        bool changedDeck = _lastDisplayedDeckId != deck.Id;
        if (changedDeck)
        {
            _gridScroll = 0f;
            _lastDisplayedDeckId = deck.Id;
        }

        OpponentDeckSnapshot viewDeck = RuntimeBridge.BuildViewDeck(deck);
        _gridView?.Sync(viewDeck, GetCardManager());
        _gridMaxScroll = _gridView?.MaxScrollOffset ?? 0f;
        _gridScroll = Mathf.Clamp(_gridScroll, 0f, _gridMaxScroll);
        _gridView?.SetScrollOffset(_gridScroll);
        _gridView?.SetVisible(_panelVisible);
        if (_gridImage != null)
        {
            _gridImage.texture = _gridView?.Texture;
            _gridImage.enabled = _gridView?.Texture != null;
        }

        if (deck.LeaderTemplateId > 0)
        {
            _leaderRoot.SetActive(true);
            var leaderDeck = new OpponentDeckSnapshot
            {
                IsMultiplayer = true,
                OpponentFaction = FactionCatalog.ToEnum(deck.Faction),
                LeaderTemplateId = deck.LeaderTemplateId,
                LeaderProvision = RuntimeBridge.GetProvision(deck.LeaderTemplateId)
            };
            leaderDeck.Cards.Add(new OpponentCardSlot
            {
                InstanceId = 1,
                Known = true,
                Order = 0,
                Definition = new CardDefinition(deck.LeaderTemplateId, false),
                Provision = RuntimeBridge.GetProvision(deck.LeaderTemplateId)
            });
            _leaderView?.Sync(leaderDeck, GetCardManager());
            _leaderView?.SetVisible(_panelVisible);
            if (_leaderImage != null)
            {
                _leaderImage.texture = _leaderView?.Texture;
                _leaderImage.enabled = _leaderView?.Texture != null;
            }
        }
        else
        {
            _leaderRoot.SetActive(false);
            _leaderView?.SetVisible(false);
        }

        if (deck.StratagemTemplateId > 0)
        {
            _stratagemRoot.SetActive(true);
            var stratagemDeck = new OpponentDeckSnapshot
            {
                IsMultiplayer = true,
                OpponentFaction = FactionCatalog.ToEnum(deck.Faction),
                LeaderTemplateId = deck.LeaderTemplateId,
                LeaderProvision = RuntimeBridge.GetProvision(deck.LeaderTemplateId)
            };
            stratagemDeck.Cards.Add(new OpponentCardSlot
            {
                InstanceId = 1,
                Known = true,
                Order = 0,
                Definition = new CardDefinition(deck.StratagemTemplateId, false),
                Provision = RuntimeBridge.GetProvision(deck.StratagemTemplateId)
            });
            _stratagemView?.Sync(stratagemDeck, GetCardManager());
            _stratagemView?.SetVisible(_panelVisible);
            if (_stratagemImage != null)
            {
                _stratagemImage.texture = _stratagemView?.Texture;
                _stratagemImage.enabled = _stratagemView?.Texture != null;
            }
        }
        else
        {
            _stratagemRoot.SetActive(false);
            _stratagemView?.SetVisible(false);
        }

        // In Gwent the deck budget is 150 plus the leader's provision value.
        // Do not trust the cached ProvisionCost from older store versions.
        int total = 150 + RuntimeBridge.GetProvision(deck.LeaderTemplateId);
        int used = RuntimeBridge.SumCardProvisions(deck);
        int remaining = total - used;
        string source = deck.Source == "player_library" ? "手动添加" : "对手战绩";
        _deckMetaText.text =
            $"上次记录 {ShortDate(deck.LastSeenUtc)}  ·  {source}  ·  {deck.TotalCardCount} 张牌  ·  " +
            $"总人口 {total}  ·  <color={ColorTitleHex}>剩余 {remaining}人口</color>";
    }

    private const string ColorTitleHex = "#F2D57F";

    private static CardManager? GetCardManager()
    {
        try
        {
            var app = GwentApp.Instance;
            var game = app?.CurrentGame;
            var controller = game?.GameController;
            return controller?.CardManager;
        }
        catch
        {
            return null;
        }
    }

    public void SetPanelVisible(bool visible)
    {
        if (!_created)
            return;
        if (_panelVisible == visible)
            return;
        _panelVisible = visible;
        CrimsonCursorEventGate.ArmUntilPointersReleased();
        _viewerRoot.SetActive(visible);
        _graphicRaycaster.enabled = visible;
        if (visible)
        {
            _searchActive = false;
            _scrollbarDragKind = ScrollbarDragKind.None;
            _logInitialized = false;
            // 首次打开时，本地已有数据就直接选中最近的对手。
            if (string.IsNullOrEmpty(_selectedOpponentId) && Store.Opponents.Count > 0)
                SelectLatestOpponent();
            else
                RefreshAfterStoreChange();
        }
        else
        {
            HideFactionStatTooltip();
            HideCardTooltip();
            _searchActive = false;
            _searchQuery = string.Empty;
            _imeComposition = string.Empty;
            try
            {
                UnityEngine.Input.imeCompositionMode = UnityEngine.IMECompositionMode.Auto;
            }
            catch
            {
            }
            CloseAllPopups();
            _scrollbarDragKind = ScrollbarDragKind.None;
            _gridView?.SetVisible(false);
            _leaderView?.SetVisible(false);
            _stratagemView?.SetVisible(false);
        }
    }

    private void CloseAllPopups()
    {
        _opponentDropdownOpen = false;
        if (_opponentDropdownGo != null)
            _opponentDropdownGo.SetActive(false);
        if (_choiceGo != null)
            _choiceGo.SetActive(false);
        if (_playerPickerGo != null)
            _playerPickerGo.SetActive(false);
        CloseDeckContext();
    }

    private static bool Hit(RectTransform? rect, Vector2 point)
    {
        return rect != null && rect.gameObject.activeInHierarchy &&
               RectTransformUtility.RectangleContainsScreenPoint(rect, point, null);
    }

    private void OpenOpponentDropdown(bool resetQuery)
    {
        if (resetQuery)
            _searchQuery = string.Empty;
        _searchActive = !resetQuery;
        _opponentDropdownOpen = true;
        _opponentDropdownGo.SetActive(true);
        _opponentDropdownGo.transform.SetAsLastSibling();
        UpdateSearchField();
        UpdateOpponentDropdown();
        RestoreOpponentDropdownAroundSelection(true);
    }

    private void CloseOpponentDropdown(bool clearQuery)
    {
        _opponentDropdownOpen = false;
        _searchActive = false;
        if (clearQuery)
            _searchQuery = string.Empty;
        if (_opponentDropdownGo != null)
            _opponentDropdownGo.SetActive(false);
        UpdateSearchField();
    }

    private void RefreshFilteredOpponents()
    {
        _visibleOpponents.Clear();
        for (int i = 0; i < Store.Opponents.Count; i++)
        {
            OpponentRecord opponent = Store.Opponents[i];
            if (OpponentMatches(opponent, _searchQuery))
                _visibleOpponents.Add(opponent);
        }
        _visibleOpponents.Sort(CompareOpponentsForList);
    }

    private int CompareOpponentsForList(OpponentRecord a, OpponentRecord b)
    {
        int cmp;
        if (_opponentSortKey == OpponentSortKey.Encounters)
            cmp = b.Encounters.CompareTo(a.Encounters);
        else
            cmp = UtcDate.Compare(b.LastSeenUtc, a.LastSeenUtc);
        if (cmp == 0)
            cmp = UtcDate.Compare(b.LastSeenUtc, a.LastSeenUtc);
        if (!_opponentSortDescending)
            cmp = -cmp;
        return cmp != 0 ? cmp : string.CompareOrdinal(a.Id, b.Id);
    }

    private void ToggleOpponentSort(OpponentSortKey key)
    {
        if (_opponentSortKey == key)
            _opponentSortDescending = !_opponentSortDescending;
        else
        {
            _opponentSortKey = key;
            _opponentSortDescending = true;
        }
        UpdateOpponentDropdown();
        RestoreOpponentDropdownAroundSelection(true);
    }

    private void RestoreOpponentDropdownAroundSelection(bool refresh)
    {
        if (_selectedOpponentId.Length > 0)
        {
            int selectedIndex = -1;
            for (int i = 0; i < _visibleOpponents.Count; i++)
            {
                if (_visibleOpponents[i].Id == _selectedOpponentId)
                {
                    selectedIndex = i;
                    break;
                }
            }
            if (selectedIndex >= 0)
            {
                int maxScroll = Math.Max(0, _visibleOpponents.Count - OpponentVisibleRows);
                _opponentDropdownScroll = Math.Clamp(
                    selectedIndex - OpponentVisibleRows / 2, 0, maxScroll);
            }
        }
        if (refresh)
            UpdateOpponentDropdown();
    }

    private bool OpponentMatches(OpponentRecord opponent, string query)
    {
        string q = query.Trim();
        if (q.Length == 0)
            return true;
        string lower = q.ToLowerInvariant();
        if ((opponent.Name ?? string.Empty).ToLowerInvariant().Contains(lower))
            return true;
        if ((opponent.Profile?.Username ?? string.Empty).ToLowerInvariant().Contains(lower))
            return true;
        return false;
    }

    private void UpdateOpponentDropdown()
    {
        RefreshFilteredOpponents();
        int maxScroll = Math.Max(0, _visibleOpponents.Count - OpponentVisibleRows);
        _opponentDropdownScroll = Math.Clamp(_opponentDropdownScroll, 0, maxScroll);
        RequestNameLookupForVisibleBlocks();
        bool seenActive = _opponentSortKey == OpponentSortKey.LastSeen;
        bool countActive = _opponentSortKey == OpponentSortKey.Encounters;
        string arrow = _opponentSortDescending ? "▼" : "▲";
        _opponentHeaderSeen.text = seenActive ? "上次相遇时间 " + arrow : "上次相遇时间";
        _opponentHeaderSeen.color = seenActive ? ColorTitle : ColorMuted;
        _opponentHeaderEncounters.text = countActive ? "次数 " + arrow : "次数";
        _opponentHeaderEncounters.color = countActive ? ColorTitle : ColorMuted;
        string sortLabel = _opponentSortKey == OpponentSortKey.Encounters
            ? "次数（" + (_opponentSortDescending ? "多→少" : "少→多") + "）"
            : "上次相遇（" + (_opponentSortDescending ? "新→旧" : "旧→新") + "）";
        if (_searchActive)
        {
            _opponentDropdownInfo.text =
                $"搜索结果（昵称）  ·  “{Truncate(EscapeRich(_searchQuery), 30)}”  ·  排序：{sortLabel}  ·  " +
                $"共 {_visibleOpponents.Count} 位" +
                (_visibleOpponents.Count == 0 ? "  ·  没有匹配的对手" : string.Empty);
        }
        else
        {
            _opponentDropdownInfo.text =
                $"对手列表  ·  排序：{sortLabel}  ·  共 {_visibleOpponents.Count} 位" +
                (_visibleOpponents.Count == 0 ? "  ·  没有匹配的对手" : string.Empty);
        }

        bool showScrollbar = maxScroll > 0;
        if (_opponentScrollbarTrack != null)
            _opponentScrollbarTrack.gameObject.SetActive(showScrollbar);
        if (_opponentScrollbarThumb != null)
        {
            _opponentScrollbarThumb.gameObject.SetActive(showScrollbar);
            if (showScrollbar)
            {
                float area = OpponentVisibleRows * OpponentRowHeight;
                float thumbHeight = Math.Max(22f, area * OpponentVisibleRows / _visibleOpponents.Count);
                float thumbTop = 50f + (area - thumbHeight) * _opponentDropdownScroll / maxScroll;
                PlaceTopLeft(_opponentScrollbarThumb.rectTransform, 855f, thumbTop, 8f, thumbHeight);
            }
        }

        for (int i = 0; i < OpponentVisibleRows; i++)
        {
            int index = _opponentDropdownScroll + i;
            RowWidget row = _opponentRows[i];
            if (index >= _visibleOpponents.Count)
            {
                row.Background.gameObject.SetActive(false);
                row.Text.gameObject.SetActive(false);
                continue;
            }
            OpponentRecord opponent = _visibleOpponents[index];
            string name = Truncate(EscapeRich(DisplayOpponentName(opponent)), 27);
            string seen = ShortDate(opponent.LastSeenUtc);
            string count = opponent.Encounters.ToString(CultureInfo.InvariantCulture);
            string faction = Truncate(EscapeRich(FactionCatalog.Display(opponent.LastFaction)), 8);
            string leader = Truncate(EscapeRich(LeaderName(opponent.LastLeaderTemplateId)), 20);
            row.Text.text =
                $"<pos=0%>{name}<pos=35%>{seen}<pos=63%>{count}<pos=71%>{faction}<pos=83%>{leader}";
            row.Background.gameObject.SetActive(true);
            row.Text.gameObject.SetActive(true);
            row.Background.color = opponent.Id == _selectedOpponentId
                ? new Color(0.25f, 0.20f, 0.11f, 0.99f)
                : (i % 2 == 1 ? ColorRowAlt : ColorRow);
        }
    }

    private void RequestNameLookupForVisibleBlocks()
    {
        if (_searchActive || _visibleOpponents.Count == 0)
            return;
        int first = _opponentDropdownScroll;
        int last = Math.Min(_visibleOpponents.Count - 1, first + OpponentVisibleRows - 1);
        if (last < first)
            return;
        int blockStart = first / NameLookupPageSize * NameLookupPageSize;
        while (blockStart <= last)
        {
            int blockEnd = Math.Min(blockStart + NameLookupPageSize, _visibleOpponents.Count);
            Controller.RequestNameLookupRange(_visibleOpponents, blockStart, blockEnd, blockStart == 0);
            blockStart += NameLookupPageSize;
        }
    }

    private void UpdateScrollbarDrag()
    {
        if (_scrollbarDragKind == ScrollbarDragKind.None)
            return;
        if (!Win32Input.IsLeftMouseDown(Win32Input.IsGameForeground()))
        {
            _scrollbarDragKind = ScrollbarDragKind.None;
            return;
        }
        if (!Win32Input.TryGetGameMousePosition(out Vector2 point))
            return;
        if (_scrollbarDragKind == ScrollbarDragKind.OpponentList)
            ApplyOpponentScrollbarDrag(point);
        else if (_scrollbarDragKind == ScrollbarDragKind.Log)
            ApplyLogScrollbarDrag(point);
        else if (_scrollbarDragKind == ScrollbarDragKind.DeckList)
            ApplyDeckScrollbarDrag(point);
    }

    private void BeginScrollbarDrag(Vector2 point, bool log)
    {
        Image? track = log ? _logScrollbarTrack : _opponentScrollbarTrack;
        Image? thumb = log ? _logScrollbarThumb : _opponentScrollbarThumb;
        if (track == null || thumb == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                track.rectTransform, point, null, out Vector2 local))
            return;
        float pointerFromTop = -local.y;
        float thumbTop = log
            ? -thumb.rectTransform.anchoredPosition.y - (LogTop + 22f)
            : -thumb.rectTransform.anchoredPosition.y - 50f;
        bool onThumb = pointerFromTop >= thumbTop &&
                       pointerFromTop <= thumbTop + thumb.rectTransform.rect.height;
        _scrollbarDragKind = log ? ScrollbarDragKind.Log : ScrollbarDragKind.OpponentList;
        _scrollbarDragOffset = onThumb
            ? pointerFromTop - thumbTop
            : thumb.rectTransform.rect.height * 0.5f;
        if (log)
            ApplyLogScrollbarDrag(point);
        else
            ApplyOpponentScrollbarDrag(point);
    }

    private void ApplyOpponentScrollbarDrag(Vector2 point)
    {
        if (!_opponentDropdownOpen || _opponentScrollbarTrack == null)
        {
            _scrollbarDragKind = ScrollbarDragKind.None;
            return;
        }
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _opponentScrollbarTrack.rectTransform, point, null, out Vector2 local))
            return;
        float trackHeight = OpponentVisibleRows * OpponentRowHeight;
        float thumbHeight = _opponentScrollbarThumb.rectTransform.rect.height;
        float maxTop = trackHeight - thumbHeight;
        int maxScroll = Math.Max(0, _visibleOpponents.Count - OpponentVisibleRows);
        if (maxTop <= 0f || maxScroll <= 0)
        {
            _scrollbarDragKind = ScrollbarDragKind.None;
            return;
        }
        float top = Mathf.Clamp(-local.y - _scrollbarDragOffset, 0f, maxTop);
        _opponentDropdownScroll = Mathf.Clamp(Mathf.RoundToInt(top / maxTop * maxScroll), 0, maxScroll);
        UpdateOpponentDropdown();
    }

    private void BeginDeckScrollbarDrag(Vector2 point)
    {
        if (_deckScrollbarTrack == null || _deckScrollbarThumb == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _deckScrollbarTrack.rectTransform, point, null, out Vector2 local))
            return;
        float pointerFromTop = -local.y;
        float thumbTop = -_deckScrollbarThumb.rectTransform.anchoredPosition.y - DeckViewportTop;
        bool onThumb = pointerFromTop >= thumbTop &&
                       pointerFromTop <= thumbTop + _deckScrollbarThumb.rectTransform.rect.height;
        _scrollbarDragKind = ScrollbarDragKind.DeckList;
        _scrollbarDragOffset = onThumb
            ? pointerFromTop - thumbTop
            : _deckScrollbarThumb.rectTransform.rect.height * 0.5f;
        ApplyDeckScrollbarDrag(point);
    }

    private void ApplyDeckScrollbarDrag(Vector2 point)
    {
        if (_deckScrollbarTrack == null || _deckScrollbarThumb == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _deckScrollbarTrack.rectTransform, point, null, out Vector2 local))
            return;
        float thumbHeight = _deckScrollbarThumb.rectTransform.rect.height;
        float maxTop = DeckViewportHeight - thumbHeight;
        int maxScroll = Math.Max(0, _visibleDecks.Count - DeckVisibleRows);
        if (maxTop <= 0f || maxScroll <= 0)
        {
            _scrollbarDragKind = ScrollbarDragKind.None;
            return;
        }
        float top = Mathf.Clamp(-local.y - _scrollbarDragOffset, 0f, maxTop);
        int next = Mathf.Clamp(Mathf.RoundToInt(top / maxTop * maxScroll), 0, maxScroll);
        if (next != _deckScroll)
        {
            _deckScroll = next;
            CloseDeckContext();
            UpdateDeckList();
        }
    }

    private void ApplyLogScrollbarDrag(Vector2 point)
    {
        if (_logScrollbarTrack == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _logScrollbarTrack.rectTransform, point, null, out Vector2 local))
            return;
        float thumbHeight = _logScrollbarThumb.rectTransform.rect.height;
        float maxTop = _logViewportHeight - thumbHeight;
        if (maxTop <= 0f || _logMaxScroll <= 0f)
        {
            _scrollbarDragKind = ScrollbarDragKind.None;
            return;
        }
        float top = Mathf.Clamp(-local.y - _scrollbarDragOffset, 0f, maxTop);
        _logScroll = Mathf.Clamp(top / maxTop * _logMaxScroll, 0f, _logMaxScroll);
        UpdateLogScrollVisual();
    }

    private void OpenChoice(string kind)
    {
        OpponentRecord? opponent = SelectedOpponent;
        if (opponent == null || opponent.Decks.Count == 0)
        {
            Controller.AppendLog("请先选择一个有已保存卡组的对手。");
            return;
        }

        _choiceItems.Clear();
        _choiceItems.Add((string.Empty, "无条件"));
        var availableFactions = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < opponent.Decks.Count; i++)
        {
            string faction = FactionCatalog.Normalize(opponent.Decks[i].Faction);
            if (faction.Length > 0)
                availableFactions.Add(faction);
        }
        for (int i = 0; i < FactionCatalog.Canonical.Length; i++)
        {
            if (availableFactions.Contains(FactionCatalog.Canonical[i]))
                _choiceItems.Add((FactionCatalog.Canonical[i], FactionCatalog.Chinese[i]));
        }
        foreach (string faction in availableFactions)
        {
            if (FactionCatalog.IndexOf(faction) < 0)
                _choiceItems.Add((faction, FactionCatalog.Display(faction)));
        }
        _choiceHeader.text = "筛选对手卡组";
        PlaceTopLeft(_choiceRoot, DetailLeft, MainTop + DeckFilterTop + 30f, 300f, 232f);
        _choiceKind = "deckFilter";
        _choiceScroll = 0;
        _choiceGo.SetActive(true);
        _choiceGo.transform.SetAsLastSibling();
        UpdateChoiceRows();
    }

    private void OpenClearConfirmation()
    {
        if (Controller.IsImporting)
        {
            Controller.AppendLog("导入进行中，暂时不能清空本地情报。");
            UpdateLogText();
            return;
        }
        _choiceItems.Clear();
        _choiceItems.Add(("clear", "确认清空所有账号（不可恢复）"));
        _choiceItems.Add(("cancel", "取消"));
        _choiceHeader.text = "清空所有账号的本地情报？";
        // Keep the confirmation adjacent to the "清空全部" button (424,48 + 104 wide) on its right.
        PlaceTopLeft(_choiceRoot, 536f, 20f, 300f, 84f);
        _choiceKind = "clearConfirm";
        _choiceScroll = 0;
        _choiceGo.SetActive(true);
        _choiceGo.transform.SetAsLastSibling();
        UpdateChoiceRows();
    }

    private void CloseChoice()
    {
        _choiceGo.SetActive(false);
        _choiceKind = string.Empty;
        _choiceItems.Clear();
    }

    private void UpdateChoiceRows()
    {
        int maxScroll = Math.Max(0, _choiceItems.Count - ChoiceVisibleRows);
        _choiceScroll = Math.Clamp(_choiceScroll, 0, maxScroll);
        for (int i = 0; i < ChoiceVisibleRows; i++)
        {
            int index = _choiceScroll + i;
            RowWidget row = _choiceRows[i];
            if (index >= _choiceItems.Count)
            {
                row.Background.gameObject.SetActive(false);
                row.Text.gameObject.SetActive(false);
                continue;
            }
            (string id, string label) item = _choiceItems[index];
            bool current = item.id == _deckFilterFaction;
            row.Text.text = (current ? "● " : "  ") + item.label;
            row.Background.gameObject.SetActive(true);
            row.Text.gameObject.SetActive(true);
            row.Background.color = current
                ? new Color(0.25f, 0.20f, 0.11f, 0.99f)
                : (i % 2 == 1 ? ColorRowAlt : ColorRow);
        }
    }

    private void ChooseChoiceRow(int slot)
    {
        int index = _choiceScroll + slot;
        if (index < 0 || index >= _choiceItems.Count)
            return;
        string id = _choiceItems[index].Id;
        string kind = _choiceKind;
        CloseChoice();
        if (kind == "deckFilter")
            SelectDeckFilter(id);
        else if (kind == "clearConfirm" && id == "clear")
            Controller.ClearAllIntelligence();
    }

    private void OpenPlayerPicker()
    {
        if (string.IsNullOrEmpty(_selectedOpponentId))
        {
            Controller.AppendLog("手动添加前，请先在上面选择对手。");
            UpdateLogText();
            return;
        }
        _playerDeckOptions.Clear();
        _playerDeckOptions.AddRange(RuntimeBridge.ReadPlayerDeckOptions());
        _playerPickerScroll = 0;
        _playerPickerHeader.text = $"手动添加  ·  共 {_playerDeckOptions.Count} 副牌组";
        _playerPickerHint.text = "选择一副玩家牌组，把它保存为当前对手的一份卡组。";
        _playerPickerGo.SetActive(true);
        _playerPickerGo.transform.SetAsLastSibling();
        UpdatePlayerPickerRows();
    }

    private void ClosePlayerPicker()
    {
        if (_playerPickerGo != null)
            _playerPickerGo.SetActive(false);
    }

    private void UpdatePlayerPickerRows()
    {
        int count = _playerDeckOptions.Count;
        int maxScroll = Math.Max(0, count - PlayerVisibleRows);
        _playerPickerScroll = Math.Clamp(_playerPickerScroll, 0, maxScroll);
        int visible = Math.Min(count, PlayerVisibleRows);
        float pickerHeight = count == 0 ? 170f : 76f + visible * PlayerRowHeight + 18f;
        _playerPickerRoot.sizeDelta = new Vector2(890f, pickerHeight);
        _playerPickerEmpty.gameObject.SetActive(count == 0);
        if (count == 0)
        {
            _playerPickerEmpty.text = "玩家牌组库里没有可添加的牌组（新手卡组不显示）。";
        }
        for (int i = 0; i < PlayerVisibleRows; i++)
        {
            int index = _playerPickerScroll + i;
            RowWidget row = _playerPickerRows[i];
            if (index >= count)
            {
                row.Background.gameObject.SetActive(false);
                row.Text.gameObject.SetActive(false);
                continue;
            }
            PlayerDeckOption option = _playerDeckOptions[index];
            string name = Truncate(EscapeRich(string.IsNullOrWhiteSpace(option.Name) ? "未命名牌组" : option.Name), 28);
            string faction = FactionCatalog.Display(option.Faction);
            string leader = Truncate(EscapeRich(string.IsNullOrWhiteSpace(option.LeaderName) ? "--" : option.LeaderName), 22);
            row.Text.text = $"{index + 1}.  {name}  ·  {faction}  ·  {leader}";
            row.Background.gameObject.SetActive(true);
            row.Text.gameObject.SetActive(true);
            row.Background.color = i % 2 == 1 ? ColorRowAlt : ColorRow;
        }
    }

    private void ChoosePlayerPickerRow(int slot)
    {
        int index = _playerPickerScroll + slot;
        if (index < 0 || index >= _playerDeckOptions.Count)
            return;
        PlayerDeckOption option = _playerDeckOptions[index];
        SavedDeck? snapshot = RuntimeBridge.BuildPlayerLibrarySnapshot(option.Deck);
        string opponentId = _selectedOpponentId;
        ClosePlayerPicker();
        if (snapshot == null)
        {
            Controller.AppendLog($"手动添加失败：无法读取牌组「{option.Name}」。");
            UpdateLogText();
            return;
        }
        if (!Controller.ImportPlayerDeck(opponentId, snapshot))
            return;
        _deckFilterFaction = string.Empty;
        _selectedDeckId = snapshot.Id;
        _deckScroll = 0;
        _gridScroll = 0;
        _lastDisplayedDeckId = string.Empty;
        RefreshAfterStoreChange();
    }

    private void CloseDeckContext()
    {
        if (_deckContextGo != null)
            _deckContextGo.SetActive(false);
        _contextOpponentId = string.Empty;
        _contextDeckId = string.Empty;
        _contextRowSlot = -1;
    }

    private void OpenDeckContext(int slot)
    {
        int index = _deckScroll + slot;
        if (index < 0 || index >= _visibleDecks.Count)
            return;
        SavedDeck deck = _visibleDecks[index];
        _contextOpponentId = _selectedOpponentId;
        _contextDeckId = deck.Id;
        _contextRowSlot = slot;
        float x = DetailLeft + 12f;
        float y = MainTop + DeckViewportTop + slot * DeckRowHeight + DeckRowHeight;
        y = Math.Min(y, PanelHeight - 42f);
        PlaceTopLeft(_deckContextRoot, x, y, 240f, 30f);
        _deckContextGo.SetActive(true);
        _deckContextGo.transform.SetAsLastSibling();
    }

    private void HandleDeckContextClick(Vector2 point)
    {
        string opponentId = _contextOpponentId;
        string deckId = _contextDeckId;
        if (Hit(_contextDelete.Rect, point))
        {
            CloseDeckContext();
            if (Controller.DeleteOpponentDeck(opponentId, deckId))
                RefreshAfterStoreChange();
            return;
        }
        if (Hit(_contextSave.Rect, point))
        {
            CloseDeckContext();
            Controller.SaveDeckToPlayerLibrary(opponentId, deckId);
            UpdateLogText();
            return;
        }
        CloseDeckContext();
    }

    public bool HandleEscape()
    {
        if (_playerPickerGo != null && _playerPickerGo.activeSelf)
        {
            ClosePlayerPicker();
            return true;
        }
        if (_choiceGo != null && _choiceGo.activeSelf)
        {
            CloseChoice();
            return true;
        }
        if (_opponentDropdownOpen)
        {
            CloseOpponentDropdown(true);
            return true;
        }
        if (_deckContextGo != null && _deckContextGo.activeSelf)
        {
            CloseDeckContext();
            return true;
        }
        if (_searchActive)
        {
            _searchActive = false;
            return true;
        }
        return false;
    }

    public bool HandleClick(Vector2 point)
    {
        if (!_created || !_panelVisible)
            return false;

        if (_playerPickerGo != null && _playerPickerGo.activeSelf)
        {
            if (Hit(_playerPickerClose.Rect, point))
            {
                ClosePlayerPicker();
                return true;
            }
            for (int i = 0; i < PlayerVisibleRows; i++)
            {
                if (Hit(_playerPickerRows[i].Rect, point))
                {
                    ChoosePlayerPickerRow(i);
                    return true;
                }
            }
            if (!Hit(_playerPickerRoot, point))
                ClosePlayerPicker();
            return true;
        }

        if (_choiceGo != null && _choiceGo.activeSelf)
        {
            for (int i = 0; i < ChoiceVisibleRows; i++)
            {
                if (Hit(_choiceRows[i].Rect, point))
                {
                    ChooseChoiceRow(i);
                    return true;
                }
            }
            if (!Hit(_choiceRoot, point))
                CloseChoice();
            return true;
        }

        if (_opponentDropdownOpen)
        {
            if (Hit(_opponentScrollbarTrack.rectTransform, point))
            {
                BeginScrollbarDrag(point, false);
                return true;
            }
            if (Hit(_opponentHeaderSeen.rectTransform, point))
            {
                ToggleOpponentSort(OpponentSortKey.LastSeen);
                return true;
            }
            if (Hit(_opponentHeaderEncounters.rectTransform, point))
            {
                ToggleOpponentSort(OpponentSortKey.Encounters);
                return true;
            }
            for (int i = 0; i < OpponentVisibleRows; i++)
            {
                if (Hit(_opponentRows[i].Rect, point))
                {
                    int index = _opponentDropdownScroll + i;
                    if (index < _visibleOpponents.Count)
                    {
                        string id = _visibleOpponents[index].Id;
                        CloseOpponentDropdown(true);
                        SelectOpponentById(id);
                    }
                    return true;
                }
            }
            if (Hit(_searchField.Rect, point))
            {
                CloseOpponentDropdown(true);
                return true;
            }
            if (Hit(_opponentSearchField.Rect, point))
            {
                _searchActive = true;
                return true;
            }
            if (!Hit(_opponentDropdownRoot, point))
                CloseOpponentDropdown(true);
            return true;
        }

        if (_deckContextGo != null && _deckContextGo.activeSelf)
        {
            HandleDeckContextClick(point);
            return true;
        }

        if (Hit(_closeButton.Rect, point))
        {
            SetPanelVisible(false);
            return true;
        }
        if (Hit(_importButton.Rect, point))
        {
            Controller.StartImport();
            UpdateLogText();
            return true;
        }
        if (Hit(_clearAllButton.Rect, point))
        {
            OpenClearConfirmation();
            return true;
        }
        if (Hit(_searchField.Rect, point))
        {
            OpenOpponentDropdown(true);
            return true;
        }
        if (Hit(_opponentSearchField.Rect, point))
        {
            _searchActive = true;
            if (!_opponentDropdownOpen)
                OpenOpponentDropdown(false);
            return true;
        }
        if (Hit(_importPlayerDeckButton.Rect, point))
        {
            OpenPlayerPicker();
            return true;
        }
        if (Hit(_factionDropdown.Rect, point))
        {
            OpenChoice("deckFilter");
            return true;
        }
        if (Hit(_logScrollbarTrack.rectTransform, point))
        {
            BeginScrollbarDrag(point, true);
            return true;
        }
        if (Hit(_deckScrollbarTrack.rectTransform, point))
        {
            BeginDeckScrollbarDrag(point);
            return true;
        }

        for (int i = 0; i < DeckVisibleRows; i++)
        {
            if (Hit(_deckRows[i].Rect, point))
            {
                int index = _deckScroll + i;
                if (index < _visibleDecks.Count)
                    SelectDeck(_visibleDecks[index]);
                return true;
            }
        }

        if (_searchActive)
        {
            _searchActive = false;
            _searchQuery = string.Empty;
            UpdateSearchField();
        }
        return Hit(_panelRect, point);
    }

    public void HandleRightClick(Vector2 point)
    {
        if (!_created || !_panelVisible)
            return;
        if ((_playerPickerGo != null && _playerPickerGo.activeSelf) ||
            (_choiceGo != null && _choiceGo.activeSelf) || _opponentDropdownOpen)
            return;
        if (Hit(_deckScrollbarTrack.rectTransform, point))
            return;
        if (_deckContextGo != null && _deckContextGo.activeSelf)
        {
            CloseDeckContext();
            return;
        }
        for (int i = 0; i < DeckVisibleRows; i++)
        {
            if (Hit(_deckRows[i].Rect, point))
            {
                OpenDeckContext(i);
                return;
            }
        }
    }

    public bool PointerOverOpenButton(Vector2 point)
    {
        return _created && Hit(_openButton.Rect, point);
    }

    public bool IsOpenButtonPressActive => _openButtonPressActive;

    public void BeginOpenButtonPress(Vector2 mouse)
    {
        _openButtonPressActive = true;
        _openButtonDragging = false;
        _openButtonPressCanvas = ScreenToCanvasTopLeft(mouse);
        _openButtonPressCenterX = _openButtonCenterX;
        _openButtonPressCenterY = _openButtonCenterY;
    }

    public void UpdateOpenButtonDrag(Vector2 mouse)
    {
        if (!_openButtonPressActive)
            return;
        Vector2 point = ScreenToCanvasTopLeft(mouse);
        if (!_openButtonDragging &&
            Vector2.Distance(point, _openButtonPressCanvas) < 4f)
            return;
        _openButtonDragging = true;
        SetOpenButtonCenter(
            _openButtonPressCenterX + point.x - _openButtonPressCanvas.x,
            _openButtonPressCenterY + point.y - _openButtonPressCanvas.y);
    }

    public bool EndOpenButtonPress()
    {
        if (!_openButtonPressActive)
            return false;
        bool click = !_openButtonDragging;
        _openButtonPressActive = false;
        _openButtonDragging = false;
        if (!click)
        {
            SecretServicePlugin.OpenButtonX.Value = _openButtonCenterX;
            SecretServicePlugin.OpenButtonY.Value = _openButtonCenterY;
        }
        return click;
    }

    public void CancelOpenButtonPress()
    {
        if (_openButtonPressActive && _openButtonDragging)
        {
            SecretServicePlugin.OpenButtonX.Value = _openButtonCenterX;
            SecretServicePlugin.OpenButtonY.Value = _openButtonCenterY;
        }
        _openButtonPressActive = false;
        _openButtonDragging = false;
    }

    private void ClampOpenButtonCenter()
    {
        float width = _canvasRect != null && _canvasRect.rect.width > 0f ? _canvasRect.rect.width : 1920f;
        float height = _canvasRect != null && _canvasRect.rect.height > 0f ? _canvasRect.rect.height : 1080f;
        float half = OpenButtonSize * 0.5f + 2f;
        _openButtonCenterX = Mathf.Clamp(_openButtonCenterX, half, width - half);
        _openButtonCenterY = Mathf.Clamp(_openButtonCenterY, half, height - half);
    }

    private void SetOpenButtonCenter(float centerX, float centerY)
    {
        _openButtonCenterX = centerX;
        _openButtonCenterY = centerY;
        ClampOpenButtonCenter();
        if (_openButton != null)
        {
            float half = OpenButtonSize * 0.5f;
            PlaceTopLeft(_openButton.Rect, _openButtonCenterX - half, _openButtonCenterY - half,
                OpenButtonSize, OpenButtonSize);
            PlaceTopLeft(_openButton.Label.rectTransform, _openButtonCenterX - half + 2f,
                _openButtonCenterY - half + 2f, OpenButtonSize - 4f, OpenButtonSize - 4f);
        }
        if (_openButtonAlertBadge != null)
        {
            PlaceTopLeft(_openButtonAlertBadge.GetComponent<RectTransform>(),
                _openButtonCenterX + 13f, _openButtonCenterY - 47f, 28f, 28f);
        }
        if (_openButtonAlertActive)
            UpdateOpenButtonAlert();
    }

    public void SetOpenButtonVisible(bool visible)
    {
        if (_openButton == null)
            return;
        if (_openButton.Rect != null)
            _openButton.Rect.gameObject.SetActive(visible);
        if (_openButton.Label != null)
            _openButton.Label.gameObject.SetActive(visible);
        if (!visible)
            SetOpenButtonAlert(false);
    }

    public void SetOpenButtonAlert(bool active)
    {
        if (!_created)
            return;
        _openButtonAlertActive = active;
        if (_openButtonAlertRing != null)
        {
            _openButtonAlertRing.enabled = active;
            if (!active)
                _openButtonAlertRing.color = new Color(1f, 0.82f, 0.35f, 0f);
        }
        if (_openButtonAlertBadge != null)
            _openButtonAlertBadge.SetActive(active);
        if (_openButton != null && _openButton.Label != null)
        {
            _openButton.Label.text = active ? "情报处有记录" : "情报处";
            _openButton.Label.fontSize = active ? 12f : 16f;
        }
        if (active)
            UpdateOpenButtonAlert();
    }

    public void UpdateOpenButtonAlert()
    {
        if (!_created || !_openButtonAlertActive || _openButtonAlertRing == null)
            return;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
        float size = OpenButtonSize + 10f + 8f * pulse;
        PlaceTopLeft(_openButtonAlertRing.rectTransform, _openButtonCenterX - size * 0.5f,
            _openButtonCenterY - size * 0.5f, size, size);
        _openButtonAlertRing.color = new Color(1f, 0.82f, 0.35f, 0.18f + 0.72f * pulse);
    }

    public void ShowKnownDeckAlert(OpponentRecord opponent, int leaderTemplateId, int matchingDecks)
    {
        if (!_created)
            return;
        _knownAlertOpponentId = opponent.Id;
        _knownAlertLeaderId = leaderTemplateId;
        SetOpenButtonAlert(true);
    }

    public void ClearKnownDeckAlert()
    {
        _knownAlertOpponentId = string.Empty;
        _knownAlertLeaderId = 0;
        SetOpenButtonAlert(false);
    }

    public void ApplyPendingKnownDeckAlert()
    {
        if (!_created || _knownAlertOpponentId.Length == 0)
            return;
        string opponentId = _knownAlertOpponentId;
        int leaderId = _knownAlertLeaderId;
        _knownAlertOpponentId = string.Empty;
        _knownAlertLeaderId = 0;
        SetOpenButtonAlert(false);
        SelectOpponentLeaderDeck(opponentId, leaderId);
    }

    public void Tick()
    {
        if (!_created || !_panelVisible)
            return;
        _importButton.Label.text = ImportButtonText();
        UpdateScrollbarDrag();
        ProcessSearchInput();
        UpdateFactionStatTooltip();
        UpdateCardTooltip();
        HandleWheel();
        _gridView?.Tick();
        _leaderView?.Tick();
        _stratagemView?.Tick();
    }

    private void ProcessSearchInput()
    {
        try
        {
            // Gwent's own search fields use Unity's IME composition path.
            // Enable that path while our search field is active.
            UnityEngine.Input.imeCompositionMode = _searchActive
                ? UnityEngine.IMECompositionMode.On
                : UnityEngine.IMECompositionMode.Auto;
        }
        catch
        {
            // Input.imeCompositionMode is unavailable on some input backends.
        }
        if (!_searchActive)
        {
            if (_imeComposition.Length > 0)
            {
                _imeComposition = string.Empty;
                UpdateSearchField();
            }
            return;
        }

        bool changed = false;
        string oldComposition = _imeComposition;
        string composition = string.Empty;
        try
        {
            composition = UnityEngine.Input.compositionString ?? string.Empty;
        }
        catch
        {
            composition = string.Empty;
        }
        _imeComposition = composition;

        // Input.inputString only contains ASCII, so it never receives the
        // Chinese characters committed by an IME. Treat the composition ending
        // as a CJK commit (full-width punctuation included), but ignore pure
        // ASCII pinyin and Esc cancellation.
        if (oldComposition.Length > 0 && composition.Length == 0)
        {
            bool escape = false;
            try
            {
                escape = UnityEngine.Input.GetKeyDown(KeyCode.Escape);
            }
            catch
            {
            }
            string committed = oldComposition.Trim();
            if (!escape && ContainsNonAscii(committed))
            {
                _searchQuery = (_searchQuery + committed).Trim();
                if (_searchQuery.Length > 60)
                    _searchQuery = _searchQuery.Substring(0, 60);
                changed = true;
            }
        }

        try
        {
            bool ctrl = UnityEngine.Input.GetKey(KeyCode.LeftControl) ||
                        UnityEngine.Input.GetKey(KeyCode.RightControl);

            if (ctrl && UnityEngine.Input.GetKeyDown(KeyCode.V))
            {
                try
                {
                    string pasted = GUIUtility.systemCopyBuffer ?? string.Empty;
                    var clean = new StringBuilder();
                    for (int i = 0; i < pasted.Length && clean.Length < 60; i++)
                    {
                        char c = pasted[i];
                        if (!char.IsControl(c))
                            clean.Append(c);
                    }
                    _searchQuery = (_searchQuery + clean.ToString()).Trim();
                    if (_searchQuery.Length > 60)
                        _searchQuery = _searchQuery.Substring(0, 60);
                    changed = true;
                }
                catch
                {
                    // Clipboard access is best-effort.
                }
            }
            else if (!ctrl)
            {
                string typed = UnityEngine.Input.inputString ?? string.Empty;
                if (typed.Length > 0)
                {
                    var sb = new StringBuilder(_searchQuery);
                    for (int i = 0; i < typed.Length; i++)
                    {
                        char c = typed[i];
                        if (c == '\b')
                        {
                            if (sb.Length > 0)
                                sb.Length--;
                        }
                        else if (c == '\n' || c == '\r')
                        {
                            // Reserved for selection below.
                        }
                        else if (!char.IsControl(c))
                        {
                            sb.Append(c);
                        }
                    }
                    if (sb.Length > 60)
                        sb.Length = 60;
                    string next = sb.ToString();
                    if (next != _searchQuery)
                    {
                        _searchQuery = next;
                        changed = true;
                    }
                }
            }

        }
        catch
        {
            // Legacy input can be unavailable in some backend configurations.
        }

        if (changed)
        {
            _searchActive = true;
            _opponentDropdownOpen = true;
            _opponentDropdownScroll = 0;
            _opponentDropdownGo.SetActive(true);
            _opponentDropdownGo.transform.SetAsLastSibling();
            UpdateSearchField();
            UpdateOpponentDropdown();
        }
        else if (composition != oldComposition)
        {
            UpdateSearchField();
        }
    }

    private void UpdateFactionStatTooltip()
    {
        if (!_panelVisible || _factionStatTooltipGo == null ||
            _opponentDropdownOpen || _choiceGo.activeSelf || _playerPickerGo.activeSelf ||
            _deckContextGo.activeSelf ||
            !Win32Input.TryGetGameMousePosition(out Vector2 mouse))
        {
            HideFactionStatTooltip();
            return;
        }

        string tip = string.Empty;
        for (int i = 0; i < _detailFactionSlots.Length && tip.Length == 0; i++)
        {
            DetailFactionSlot slot = _detailFactionSlots[i];
            if (!slot.Root.activeSelf)
                continue;
            if (Hit(slot.CurrentText.rectTransform, mouse) || Hit(slot.CurrentIcon.rectTransform, mouse))
                tip = "当前分数 · 本赛季当前分数";
            else if (Hit(slot.PeakText.rectTransform, mouse) || Hit(slot.PeakIcon.rectTransform, mouse))
                tip = "峰值分数 · 本赛季最高分数";
            else if (Hit(slot.GamesText.rectTransform, mouse) || Hit(slot.GamesIcon.rectTransform, mouse))
                tip = "对局数 · 本赛季该阵营总对局";
            else if (Hit(slot.WinRateText.rectTransform, mouse))
                tip = "胜率 · 本赛季该阵营胜场 / 总对局";
        }

        if (tip.Length == 0)
        {
            HideFactionStatTooltip();
            return;
        }
        if (!_factionStatTooltipGo.activeSelf)
            _factionStatTooltipGo.SetActive(true);
        if (tip != _factionStatTooltipShown)
        {
            _factionStatTooltipShown = tip;
            _factionStatTooltipText.text = tip;
        }
        Vector2 point = ScreenToCanvasTopLeft(mouse);
        float width = 228f;
        float height = 26f;
        float x = Mathf.Clamp(point.x + 14f, 4f, Mathf.Max(4f, _canvasRect.rect.width - width - 4f));
        float y = Mathf.Clamp(point.y + 18f, 4f, Mathf.Max(4f, _canvasRect.rect.height - height - 4f));
        PlaceTopLeft(_factionStatTooltipRect, x, y, width, height);
    }

    private void HideFactionStatTooltip()
    {
        if (_factionStatTooltipGo != null && _factionStatTooltipGo.activeSelf)
            _factionStatTooltipGo.SetActive(false);
        _factionStatTooltipShown = string.Empty;
    }

    private Vector2 ScreenToCanvasTopLeft(Vector2 screen)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect, screen, null, out Vector2 local))
            return screen;
        Rect rect = _canvasRect.rect;
        return new Vector2(local.x - rect.xMin, rect.yMax - local.y);
    }

    private static bool ScreenToRectTopLeft(RectTransform rect, Vector2 screen, out Vector2 point)
    {
        point = default;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect, screen, null, out Vector2 local))
            return false;
        Rect bounds = rect.rect;
        point = new Vector2(local.x - bounds.xMin, bounds.yMax - local.y);
        return true;
    }

    private void UpdateCardTooltip()
    {
        if (!_panelVisible || _cardTooltipGo == null ||
            _opponentDropdownOpen || _choiceGo.activeSelf || _playerPickerGo.activeSelf ||
            _deckContextGo.activeSelf ||
            !Win32Input.TryGetGameMousePosition(out Vector2 mouse))
        {
            HideCardTooltip();
            return;
        }

        int templateId = 0;
        if (_gridRoot.activeInHierarchy && Hit(_gridImage.rectTransform, mouse) &&
            ScreenToRectTopLeft(_gridImage.rectTransform, mouse, out Vector2 gridPoint))
            templateId = _gridView?.TemplateAtGridPoint(gridPoint.x, gridPoint.y) ?? 0;

        if (templateId == 0 && _leaderRoot.activeInHierarchy &&
            Hit(_leaderImage.rectTransform, mouse) &&
            ScreenToRectTopLeft(_leaderImage.rectTransform, mouse, out Vector2 leaderPoint))
            templateId = _leaderView?.TemplateAtGridPoint(leaderPoint.x, leaderPoint.y) ?? 0;

        if (templateId == 0 && _stratagemRoot.activeInHierarchy &&
            Hit(_stratagemImage.rectTransform, mouse) &&
            ScreenToRectTopLeft(_stratagemImage.rectTransform, mouse, out Vector2 stratagemPoint))
            templateId = _stratagemView?.TemplateAtGridPoint(stratagemPoint.x, stratagemPoint.y) ?? 0;

        if (templateId == 0)
        {
            HideCardTooltip();
            return;
        }

        if (templateId != _cardTooltipTemplateId)
        {
            if (!_cardTooltipCache.TryGetValue(templateId, out string? description))
            {
                description = RuntimeBridge.GetCardTooltipDescription(templateId);
                _cardTooltipCache[templateId] = description;
            }
            if (string.IsNullOrWhiteSpace(description))
            {
                HideCardTooltip();
                return;
            }
            _cardTooltipTemplateId = templateId;
            _cardTooltipTitle.text = RuntimeBridge.GetCardName(templateId);
            string categories = RuntimeBridge.GetCardCategories(templateId);
            if (string.IsNullOrWhiteSpace(categories))
                categories = RuntimeBridge.GetCardTypeLabel(templateId);
            _cardTooltipCategory.text = categories;
            string factionKey = RuntimeBridge.GetCardFactionKey(templateId);
            _cardTooltipHeader.color = CardTooltipHeaderColor(factionKey);
            Sprite? factionIcon = factionKey.Length > 0 ? GetFactionIcon(factionKey) : null;
            _cardTooltipFactionMark.sprite = factionIcon;
            _cardTooltipFactionMark.enabled = factionIcon != null;
            _cardTooltipBody.text = description;
            float bodyHeight = Mathf.Clamp(
                _cardTooltipBody.GetPreferredValues(description, CardTooltipBodyWidth, 2000f).y + 4f,
                24f, 800f);
            _cardTooltipBody.rectTransform.sizeDelta = new Vector2(CardTooltipBodyWidth, bodyHeight);
            _cardTooltipHeight = CardTooltipBodyTop + bodyHeight + 14f;
        }

        if (!_cardTooltipGo.activeSelf)
            _cardTooltipGo.SetActive(true);
        Vector2 point = ScreenToCanvasTopLeft(mouse);
        float width = CardTooltipWidth;
        float canvasWidth = _canvasRect.rect.width;
        float canvasHeight = _canvasRect.rect.height;
        float x = point.x + 18f;
        if (x + width > canvasWidth - 4f)
            x = point.x - width - 18f;
        x = Mathf.Clamp(x, 4f, Mathf.Max(4f, canvasWidth - width - 4f));
        float y = Mathf.Clamp(point.y + 18f, 4f,
            Mathf.Max(4f, canvasHeight - _cardTooltipHeight - 4f));
        PlaceTopLeft(_cardTooltipRect, x, y, width, _cardTooltipHeight);
    }

    private static Color CardTooltipHeaderColor(string factionKey)
    {
        return factionKey switch
        {
            "Monster" => new Color(0.12f, 0.095f, 0.155f, 0.995f),
            "Nilfgaard" => new Color(0.13f, 0.105f, 0.075f, 0.995f),
            "NorthernKingdom" => new Color(0.065f, 0.10f, 0.16f, 0.995f),
            "Scoiatael" => new Color(0.07f, 0.125f, 0.085f, 0.995f),
            "Skellige" => new Color(0.12f, 0.085f, 0.13f, 0.995f),
            "Syndicate" => new Color(0.15f, 0.095f, 0.06f, 0.995f),
            _ => new Color(0.105f, 0.105f, 0.12f, 0.995f)
        };
    }

    private void HideCardTooltip()
    {
        if (_cardTooltipGo != null && _cardTooltipGo.activeSelf)
            _cardTooltipGo.SetActive(false);
        _cardTooltipTemplateId = 0;
    }

    private static bool ContainsNonAscii(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] >= 0x80)
                return true;
        }
        return false;
    }

    private void HandleWheel()
    {
        float wheel = 0f;
        try
        {
            wheel = UnityEngine.Input.mouseScrollDelta.y;
        }
        catch
        {
            return;
        }
        if (Mathf.Abs(wheel) < 0.001f)
            return;
        if (!Win32Input.TryGetGameMousePosition(out Vector2 point))
            return;

        if (_playerPickerGo != null && _playerPickerGo.activeSelf && Hit(_playerPickerRoot, point))
        {
            int max = Math.Max(0, _playerDeckOptions.Count - PlayerVisibleRows);
            int delta = wheel > 0 ? -1 : 1;
            _playerPickerScroll = Math.Clamp(_playerPickerScroll + delta, 0, max);
            UpdatePlayerPickerRows();
            return;
        }
        if (_choiceGo != null && _choiceGo.activeSelf && Hit(_choiceRoot, point))
        {
            int max = Math.Max(0, _choiceItems.Count - ChoiceVisibleRows);
            int delta = wheel > 0 ? -1 : 1;
            _choiceScroll = Math.Clamp(_choiceScroll + delta, 0, max);
            UpdateChoiceRows();
            return;
        }
        if (_opponentDropdownOpen && Hit(_opponentDropdownRoot, point))
        {
            int max = Math.Max(0, _visibleOpponents.Count - OpponentVisibleRows);
            int delta = wheel > 0 ? -1 : 1;
            _opponentDropdownScroll = Math.Clamp(_opponentDropdownScroll + delta, 0, max);
            UpdateOpponentDropdown();
            return;
        }
        if (_panelVisible && Hit(_logViewport, point) &&
            (_choiceGo == null || !_choiceGo.activeSelf) &&
            (_playerPickerGo == null || !_playerPickerGo.activeSelf))
        {
            _logScroll = Mathf.Clamp(_logScroll - wheel * 48f, 0f, _logMaxScroll);
            UpdateLogScrollVisual();
            return;
        }
        if (_panelVisible && Hit(_deckListViewport, point))
        {
            int max = Math.Max(0, _visibleDecks.Count - DeckVisibleRows);
            int delta = wheel > 0 ? -1 : 1;
            _deckScroll = Math.Clamp(_deckScroll + delta, 0, max);
            CloseDeckContext();
            UpdateDeckList();
            return;
        }
        if (_panelVisible && _gridRoot.activeInHierarchy && _gridMaxScroll > 0f && Hit(_gridImage.rectTransform, point))
        {
            _gridScroll = Mathf.Clamp(_gridScroll - wheel * 95f, 0f, _gridMaxScroll);
            _gridView?.SetScrollOffset(_gridScroll);
        }
    }
}
