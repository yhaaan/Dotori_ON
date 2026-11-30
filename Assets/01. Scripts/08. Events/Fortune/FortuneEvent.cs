using System;
using System.IO;
using System.Threading;
using DOTORION.Platform.Windows;
using DOTORION.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DOTORION.Events.Fortune
{
    /// <summary>
    /// 도토리온 겨울맞이 이벤트: a December calendar with one gift box a day. Today's box asks which of the six
    /// fortunes (overall, love, money, work, study, health) to read, then opens and shows that one from Naver. Opened days stay readable from
    /// the local save; a missed day stays shut. The removable event composition root, like the Chiikawa one was.
    /// </summary>
    public sealed class FortuneEvent : MonoBehaviour
    {
        private const int PanelHeight = 430;
        /// <summary>The cream sheet of the text pages; it ends above the characters in the winter scene.</summary>
        private const int SheetTop = 34, SheetHeight = 318;
        /// <summary>WinterScene.png: the snowfield along the panel's bottom edge, one UI pixel per dot.</summary>
        private const int SceneHeight = 84;
        /// <summary>Room for the string of lights along the top; every page sits this far down.</summary>
        private const int GarlandHeight = 10;
        private const int CellWidth = 64, CellHeight = 52, CellGap = 1, GridTop = 78, GridLeft = 12;
        private const float MinimumShakeSeconds = .9f, OpenSeconds = .9f;
        private const int SnowflakeCount = 70;

        // Winter night palette: navy sky, cream paper, berry red, gold.
        private static readonly Color Ink = new Color(.18f, .2f, .2f);
        private static readonly Color Muted = new Color(.42f, .47f, .44f);
        private static readonly Color Accent = new Color(.76f, .16f, .17f);
        private static readonly Color PanelColor = new Color(.082f, .176f, .376f);
        private static readonly Color PaperColor = new Color(1f, .97f, .9f);
        private static readonly Color Gold = new Color(1f, .83f, .36f);
        private static readonly Color Snow = new Color(.9f, .933f, .984f);
        private static readonly Color Sunday = new Color(1f, .667f, .647f), Saturday = new Color(.71f, .83f, 1f);
        // Days sit straight on the sky: shut ones have no tile, opened ones a faint one, special ones a clear tint.
        private static readonly Color ShutColor = new Color(1f, 1f, 1f, 0f), OpenedColor = new Color(1f, 1f, 1f, .2f);
        private static readonly Color TodayColor = new Color(1f, .83f, .36f, .6f);
        private static readonly Color ButtonRed = new Color(.78f, .19f, .19f);
        private static readonly Color ButtonGreen = new Color(.19f, .45f, .32f);
        private static readonly Color[] BulbColors =
        {
            new Color(1f, .3f, .28f), new Color(1f, .82f, .3f), new Color(.45f, .9f, .5f), new Color(.45f, .72f, 1f),
        };

        private DOTORIONView _view;
        private WindowsOverlayWindow _window;
        private Action _prepare;
        private Func<DateTimeOffset> _clock;
        private bool _previewClock;
        private FortuneStore _store;
        private FortuneSave _save;
        private NaverFortuneClient _client;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private bool _storageBlocked, _disposed;

        private Button _toggle;
        private Image _toggleBorder;
        private Sprite _frame, _frameBorder, _toggleIcon, _closedSprite, _disabledSprite, _openedSprite;
        private GameObject _panel, _setupPage, _calendarPage, _pickPage, _openingPage, _resultPage;
        private Sprite _treeSprite;
        private RectTransform[] _snowflakes;
        private Vector2[] _snowSpeeds;
        private Image[] _bulbs;
        private Texture2D _wireTexture;
        private Sprite _discSprite;
        private GameObject _todayFrame;

        // Setup
        private string _gender;
        private Button _male, _female;
        private InputField _birthInput;
        private Text _setupError;

        // Calendar
        private Text _calendarStatus;
        private readonly Button[] _cells = new Button[FortuneCalendar.Days + 1];
        private readonly Image[] _cellBackgrounds = new Image[FortuneCalendar.Days + 1];
        private readonly Image[] _boxes = new Image[FortuneCalendar.Days + 1];
        private readonly Text[] _cellTags = new Text[FortuneCalendar.Days + 1];
        private readonly Image[] _cellIcons = new Image[FortuneCalendar.Days + 1];
        private int _renderedToday = -1;

        // Pick and opening
        private Text _pickHeading, _pickHint;
        private Button _bonusButton, _bonusConfirm;
        private GameObject _bonusOverlay;
        private RawImage _bonusPrize;
        private Image _bonusBigBox;
        private Text _bonusStatus;
        private Sprite _bonusClosedSprite, _bonusOpenedSprite;
        private FortuneDay _bonusRecord;
        private float _bonusStartedAt = -1, _bonusOpenedAt = -1;
        private const int BonusTop = 284, FullTextHeight = 214, BonusTextHeight = 180;
        private const float BonusShakeSeconds = .9f, BonusRevealSeconds = .5f;
        private Func<bool> _isOnline;
        private Sprite _snowflakeSprite;
        private int _pickDay;
        private Image _bigBox;
        private Text _openingStatus;
        private Button _retry, _openingBack;
        private FortuneCategory _pendingCategory;
        private bool _fetching;
        private FortuneDay _opened;
        private float _openingStartedAt, _openedAt = -1;

        // Result
        private Text _resultHeading, _fortuneHeading, _fortuneText;
        private Image _fortuneIcon;

        // Naver's own fortune tab icons (Resources/DOTORION/Events/Fortune). Null if missing: text labels stand in.
        private readonly System.Collections.Generic.Dictionary<FortuneCategory, Sprite> _icons = new System.Collections.Generic.Dictionary<FortuneCategory, Sprite>();

        // Developer dashboard
        private GameObject _debugReset;
        private Text _debugResetLabel;
        private float _resetArmedUntil;

        public static bool IsRunning(DateTimeOffset now) => FortuneCalendar.IsRunning(now);

        /// <param name="clock">Current time; the editor can pass a December date to preview the event early.
        /// With it, the fortune Naver serves for the real today is accepted for the pretended day.</param>
        public void Initialize(DOTORIONView view, WindowsOverlayWindow window, string memberId, Action prepare,
            Func<DateTimeOffset> clock = null, string saveDirectory = null, Func<bool> isOnline = null)
        {
            _isOnline = isOnline;
            _view = view; _window = window; _prepare = prepare;
            _clock = clock ?? (() => DateTimeOffset.UtcNow);
            _previewClock = clock != null;
            _store = new FortuneStore(saveDirectory ?? Path.Combine(Application.persistentDataPath, "Events"), memberId);
            try { _save = _store.Load(); }
            catch (IOException e) { _save = new FortuneSave(); _storageBlocked = true; view.ShowFeedback(e.Message, true); }
            _client = new NaverFortuneClient();
            _closedSprite = FortunePixels.ClosedBox(true);
            _disabledSprite = FortunePixels.ClosedBox(false);
            _openedSprite = FortunePixels.OpenedBox();
            _treeSprite = FortunePixels.ChristmasTree();
            _snowflakeSprite = FortunePixels.Snowflake();
            _discSprite = FortunePixels.Disc(18);
            _bonusClosedSprite = FortunePixels.BonusBox(false);
            _bonusOpenedSprite = FortunePixels.BonusBox(true);
            LoadIcons();
            // Rewards follow the save: an install that lost its PlayerPrefs gets them back on the next start.
            GrantRewards(false);
            BuildToggle();
            BuildPanel();
            BuildDebugReset();
            ShowHome();
            _panel.SetActive(false);
        }

        private int Today => FortuneCalendar.Today(_clock());

        // ───────────────────────────── Construction ─────────────────────────────

        private void BuildToggle()
        {
            var template = _view.EventButtonTemplate;
            if (template == null) return;
            _toggle = UiFactory.CreateButton("FortuneEventToggle", template.transform.parent, _view.EventFont, "", TogglePanel);
            _toggle.colors = template.colors;
            var t = (RectTransform)template.transform;
            var neighbor = _view.EventButtonNeighbor != null ? (RectTransform)_view.EventButtonNeighbor.transform : t;
            var rect = (RectTransform)_toggle.transform;
            rect.anchorMin = neighbor.anchorMin; rect.anchorMax = neighbor.anchorMax; rect.pivot = neighbor.pivot;
            rect.sizeDelta = t.sizeDelta;
            rect.anchoredPosition = neighbor.anchoredPosition - new Vector2(neighbor.rect.width + 2, 0);
            _frame = FortunePixels.CopyButtonFrame(template.image, out _frameBorder);
            if (_frame != null) { _toggle.image.sprite = _frame; _toggle.image.type = template.image.type; }
            _toggle.image.color = Color.white;
            _toggleIcon = FortunePixels.ClosedBox(true);
            var icon = UiFactory.CreateImage("GiftBox", _toggle.transform, Color.white);
            icon.sprite = _toggleIcon; icon.raycastTarget = false;
            // One UI pixel per dot, never stretched: crisp at 100% and 200%.
            var iconRect = icon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(.5f, .5f);
            iconRect.sizeDelta = new Vector2(FortunePixels.Size, FortunePixels.Size);
            iconRect.anchoredPosition = Vector2.zero;
            if (_frameBorder != null)
            {
                _toggleBorder = UiFactory.CreateImage("FrameBorder", _toggle.transform, Color.white);
                _toggleBorder.sprite = _frameBorder; _toggleBorder.raycastTarget = false;
                _toggleBorder.type = _toggle.image.type;
                UiFactory.Stretch(_toggleBorder.rectTransform);
            }
        }

        private void BuildPanel()
        {
            var panel = UiFactory.CreateImage("FortuneEventPanel", _view.EventPanelParent, PanelColor);
            // Directly under the compact overlay (WindowsOverlayWindow.CompactWindowHeight, Windows-only).
            UiFactory.AnchorTop(panel.rectTransform, 0, 220, 480, PanelHeight);
            _panel = panel.gameObject;
            BuildSnow(panel.transform);
            BuildScene(panel.transform);
            // Hung from the lights beside the heading, on strings that start between two bulbs.
            Picture("WinterOrnaments", panel.transform, 250, 0);
            BuildGarland(panel.transform);
            var tree = UiFactory.CreateImage("Tree", panel.transform, Color.white);
            tree.sprite = _treeSprite; tree.raycastTarget = false;
            UiFactory.AnchorTop(tree.rectTransform, 12, GarlandHeight + 9, FortunePixels.TreeWidth * 2, FortunePixels.TreeHeight * 2);
            var heading = Label("Heading", panel.transform, "도토리온 겨울맞이 이벤트", 40, GarlandHeight + 10, 200, 24, 15);
            heading.fontStyle = FontStyle.Bold; heading.color = Gold;
            var close = Festive(UiFactory.CreateButton("Close", panel.transform, _view.EventFont, "닫기", () => SetPanel(false)), ButtonRed);
            UiFactory.AnchorTop((RectTransform)close.transform, 426, GarlandHeight + 10, 42, 24);
            BuildSetupPage(panel.transform);
            BuildCalendarPage(panel.transform);
            BuildPickPage(panel.transform);
            BuildOpeningPage(panel.transform);
            BuildResultPage(panel.transform);
        }

        /// <summary>A page below the lights. Pages with a lot of text sit on a cream sheet over the sky.</summary>
        private GameObject Page(string name, Transform parent, bool paper)
        {
            var page = UiFactory.CreateRect(name, parent);
            UiFactory.Stretch((RectTransform)page.transform, 0, 0, 0, GarlandHeight);
            if (paper)
            {
                var sheet = UiFactory.CreateImage("Paper", page.transform, PaperColor);
                sheet.raycastTarget = false;
                UiFactory.AnchorTop(sheet.rectTransform, 8, SheetTop, 464, SheetHeight);
                var trim = UiFactory.CreateImage("Trim", sheet.transform, Accent);
                trim.raycastTarget = false;
                UiFactory.AnchorTop(trim.rectTransform, 0, 0, 464, 3);
            }
            return page;
        }

        private static Button Festive(Button button, Color background, Color? text = null)
        {
            button.image.color = background;
            var label = button.GetComponentInChildren<Text>();
            if (label != null) label.color = text ?? Color.white;
            return button;
        }

        /// <summary>Falling snow behind every page; the cream sheets cover it where text is.</summary>
        private void BuildSnow(Transform panel)
        {
            var layer = UiFactory.CreateRect("Snow", panel);
            UiFactory.Stretch((RectTransform)layer.transform);
            _snowflakes = new RectTransform[SnowflakeCount];
            _snowSpeeds = new Vector2[SnowflakeCount];
            var random = new System.Random(1225);
            for (var i = 0; i < SnowflakeCount; i++)
            {
                var size = random.Next(2, 5);
                var flake = UiFactory.CreateImage("Flake" + i, layer.transform, new Color(1, 1, 1, .45f + (float)random.NextDouble() * .45f));
                flake.raycastTarget = false;
                UiFactory.AnchorTop(flake.rectTransform, random.Next(0, 480), random.Next(0, PanelHeight), size, size);
                _snowflakes[i] = flake.rectTransform;
                _snowSpeeds[i] = new Vector2((float)random.NextDouble() * 2 - 1, 10 + size * 5 + (float)random.NextDouble() * 6);
            }
        }

        /// <summary>The snowfield with all the characters: in front of the snow, behind every page.</summary>
        private static void BuildScene(Transform panel) => Picture("WinterScene", panel, 0, PanelHeight - SceneHeight);

        /// <summary>One of the event's pictures at one UI pixel per dot; simply absent if the file is missing.</summary>
        private static void Picture(string name, Transform parent, float x, float y)
        {
            var texture = Resources.Load<Texture2D>("DOTORION/Events/Fortune/" + name);
            if (texture == null) return;
            var picture = UiFactory.CreateRect(name, parent).AddComponent<RawImage>();
            picture.texture = texture; picture.raycastTarget = false;
            UiFactory.AnchorTop(picture.rectTransform, x, y, texture.width, texture.height);
        }

        /// <summary>A sagging string of pixel bulbs along the top edge, twinkling in turn.</summary>
        private void BuildGarland(Transform panel)
        {
            const int count = 16, spacing = 480 / count, sag = 6, height = sag + 2;
            var pixels = new Color[480 * height];
            for (var x = 0; x < 480; x++)
            {
                var t = (x % spacing + .5f) / spacing * 2 - 1;
                var drop = Mathf.RoundToInt(sag * (1 - t * t));
                // Texture rows run bottom-up; the wire is two dots thick.
                pixels[(height - 1 - drop) * 480 + x] = pixels[(height - 2 - drop) * 480 + x] = new Color(.04f, .09f, .17f);
            }
            _wireTexture = new Texture2D(480, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            _wireTexture.SetPixels(pixels); _wireTexture.Apply();
            var wire = UiFactory.CreateRect("GarlandWire", panel).AddComponent<RawImage>();
            wire.texture = _wireTexture; wire.raycastTarget = false;
            UiFactory.AnchorTop(wire.rectTransform, 0, 0, 480, height);
            _bulbs = new Image[count];
            for (var i = 0; i < count; i++)
            {
                var x = i * spacing + spacing / 2;
                var cap = UiFactory.CreateImage("BulbCap" + i, panel, new Color(.78f, .82f, .87f));
                cap.raycastTarget = false;
                UiFactory.AnchorTop(cap.rectTransform, x - 2, sag, 4, 2);
                var bulb = UiFactory.CreateImage("Bulb" + i, panel, BulbColors[i % BulbColors.Length]);
                bulb.raycastTarget = false;
                UiFactory.AnchorTop(bulb.rectTransform, x - 3, sag + 2, 6, 7);
                _bulbs[i] = bulb;
            }
        }

        private void BuildSetupPage(Transform parent)
        {
            var page = (_setupPage = Page("SetupPage", parent, true)).transform;
            var intro = Label("Intro", page, "운세를 보려면 성별과 생년월일을 알려 주세요.\n처음 한 번만 입력하며, 입력한 뒤에는 바꿀 수 없습니다.", 12, 44, 456, 40, 12);
            intro.alignment = TextAnchor.MiddleCenter;
            Label("GenderLabel", page, "성별", 96, 104, 90, 28, 13).fontStyle = FontStyle.Bold;
            _male = UiFactory.CreateButton("Male", page, _view.EventFont, "남성", () => SelectGender("m"));
            UiFactory.AnchorTop((RectTransform)_male.transform, 196, 104, 88, 28);
            _female = UiFactory.CreateButton("Female", page, _view.EventFont, "여성", () => SelectGender("f"));
            UiFactory.AnchorTop((RectTransform)_female.transform, 292, 104, 88, 28);
            Label("BirthLabel", page, "생년월일 (양력)", 96, 146, 100, 28, 13).fontStyle = FontStyle.Bold;
            var inputBackground = UiFactory.CreateImage("BirthInput", page, Color.white);
            UiFactory.AnchorTop(inputBackground.rectTransform, 196, 146, 184, 28);
            _birthInput = inputBackground.gameObject.AddComponent<InputField>();
            var value = Label("Value", inputBackground.transform, "", 8, 0, 168, 28, 13);
            var placeholder = Label("Placeholder", inputBackground.transform, "예: 19950315", 8, 0, 168, 28, 13);
            placeholder.color = new Color(.6f, .64f, .7f); placeholder.fontStyle = FontStyle.Italic;
            _birthInput.textComponent = value; _birthInput.placeholder = placeholder; _birthInput.targetGraphic = inputBackground;
            _birthInput.contentType = InputField.ContentType.IntegerNumber; _birthInput.characterLimit = 8;
            _setupError = Label("Error", page, "", 12, 184, 456, 20, 12);
            _setupError.alignment = TextAnchor.MiddleCenter; _setupError.color = new Color(.85f, .25f, .2f);
            var privacy = Label("Privacy", page, "입력한 정보는 이 PC에만 저장되고, 운세를 불러올 때 네이버에 전달됩니다.", 12, 210, 456, 20, 11);
            privacy.alignment = TextAnchor.MiddleCenter; privacy.color = Muted;
            var start = Festive(UiFactory.CreateButton("Start", page, _view.EventFont, "시작하기", SubmitProfile), ButtonRed);
            UiFactory.AnchorTop((RectTransform)start.transform, 140, 246, 200, 34);
            PaintGender();
        }

        private void BuildCalendarPage(Transform parent)
        {
            var page = (_calendarPage = Page("CalendarPage", parent, false)).transform;
            _calendarStatus = Label("Status", page, "", 12, 36, 456, 18, 12);
            _calendarStatus.alignment = TextAnchor.MiddleCenter; _calendarStatus.color = Snow;
            // The sheep wreath and the sleeping panda take the empty days before the 1st and after the 31st.
            Picture("WinterWreath", page, GridLeft, GridTop - 4);
            Picture("WinterPanda", page, GridLeft + 5 * (CellWidth + CellGap) + 13, GridTop + 4 * (CellHeight + CellGap) + 4);
            const string weekdays = "일월화수목금토";
            for (var column = 0; column < 7; column++)
            {
                var label = Label("Weekday" + column, page, weekdays[column].ToString(), GridLeft + column * (CellWidth + CellGap), 58, CellWidth, 18, 11);
                label.alignment = TextAnchor.MiddleCenter; label.fontStyle = FontStyle.Bold;
                label.color = column == 0 ? Sunday : column == 6 ? Saturday : Snow;
            }
            for (var day = 1; day <= FortuneCalendar.Days; day++)
            {
                var slot = FortuneCalendar.FirstColumn + day - 1;
                var x = GridLeft + slot % 7 * (CellWidth + CellGap);
                var y = GridTop + slot / 7 * (CellHeight + CellGap);
                var index = day;
                var cell = UiFactory.CreateButton("Day" + day, page, _view.EventFont, "", () => OnDayClicked(index), ShutColor);
                UiFactory.AnchorTop((RectTransform)cell.transform, x, y, CellWidth, CellHeight);
                var colors = cell.colors;
                // The tile is translucent, so hovering thickens it instead of changing its hue.
                colors.normalColor = colors.selectedColor = colors.disabledColor = new Color(1f, 1f, 1f, .65f);
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(.85f, .85f, .85f, 1f);
                cell.colors = colors;
                var label = cell.GetComponentInChildren<Text>();
                label.text = day.ToString(); label.fontSize = 11; label.alignment = TextAnchor.UpperLeft;
                label.rectTransform.offsetMin = new Vector2(4, 0); label.rectTransform.offsetMax = new Vector2(0, -2);
                var column = slot % 7;
                label.color = day == ChristmasThemeDay ? Accent : column == 0 ? Sunday : column == 6 ? Saturday : Color.white;
                label.fontStyle = FontStyle.Bold;
                if (day == ChristmasThemeDay) label.rectTransform.offsetMin = new Vector2(6, 0);
                if (day == ChristmasThemeDay) label.rectTransform.offsetMax = new Vector2(0, -6);
                var box = UiFactory.CreateImage("Box", cell.transform, Color.white);
                box.raycastTarget = false;
                var boxRect = box.rectTransform;
                boxRect.anchorMin = boxRect.anchorMax = boxRect.pivot = new Vector2(.5f, 0);
                boxRect.sizeDelta = new Vector2(FortunePixels.Size * 2, FortunePixels.Size * 2);
                boxRect.anchoredPosition = new Vector2(0, 4);
                var tag = UiFactory.CreateText("Tag", cell.transform, _view.EventFont, 9, TextAnchor.UpperRight, Accent, FontStyle.Bold);
                UiFactory.Stretch(tag.rectTransform, 0, 0, 3, 3);
                // Top right, clear of the box: the box art is transparent in its last two columns.
                var categoryIcon = Icon("CategoryIcon", cell.transform, 22);
                categoryIcon.rectTransform.anchorMin = categoryIcon.rectTransform.anchorMax = categoryIcon.rectTransform.pivot = new Vector2(1, 1);
                categoryIcon.rectTransform.anchoredPosition = new Vector2(-2, -2);
                _cells[day] = cell; _cellBackgrounds[day] = cell.image; _boxes[day] = box; _cellTags[day] = tag; _cellIcons[day] = categoryIcon;
                if (RewardName(day) != null) DecorateRewardCell(cell.transform, day);
            }
            _todayFrame = Frame(page);
        }

        /// <summary>
        /// Reward days stand out on every state of the calendar: their own background colour, a gold frame, and
        /// their prize drawn into the background - snowflakes falling round 1 December's box, two trees flanking
        /// 25 December's. None of it is the button's target graphic, so a shut (disabled) day keeps it bright.
        /// </summary>
        private void DecorateRewardCell(Transform cell, int day)
        {
            // Behind the date and the box: the decorations go first among the cell's children.
            var scenery = UiFactory.CreateRect("RewardScenery", cell);
            scenery.transform.SetAsFirstSibling();
            UiFactory.Stretch((RectTransform)scenery.transform);
            if (day == WinterBackgroundDay)
            {
                // (x, y from the bottom-left, scale): two large flakes low down, small ones drifting above.
                foreach (var (x, y, scale) in new[] { (3, 3, 2), (43, 3, 2), (13, 25, 1), (47, 26, 1), (5, 17, 1), (33, 40, 1) })
                    Scenery(scenery.transform, _snowflakeSprite, x, y, scale, scale == 1 ? .75f : 1f);
            }
            else
            {
                Scenery(scenery.transform, _treeSprite, 0, 3, 2, 1f);
                Scenery(scenery.transform, _treeSprite, 64 - FortunePixels.TreeWidth * 2, 3, 2, 1f);
            }

            if (day == ChristmasThemeDay)
            {
                // 25 in red on a white disc, centred on the date.
                var disc = UiFactory.CreateImage("Disc", scenery.transform, Color.white);
                disc.sprite = _discSprite; disc.raycastTarget = false;
                UiFactory.AnchorTop(disc.rectTransform, 3, 3, 18, 18);
            }
            Frame(cell);
        }

        /// <summary>A two-pixel gold frame that fills whatever it is put in.</summary>
        private static GameObject Frame(Transform parent)
        {
            var frame = UiFactory.CreateRect("Frame", parent);
            UiFactory.Stretch((RectTransform)frame.transform);
            const float edge = 2;
            foreach (var (name, min, max, offsetMin, offsetMax) in new[]
            {
                ("FrameTop", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -edge), Vector2.zero),
                ("FrameBottom", Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, edge)),
                ("FrameLeft", Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(edge, 0)),
                ("FrameRight", new Vector2(1, 0), Vector2.one, new Vector2(-edge, 0), Vector2.zero),
            })
            {
                var line = UiFactory.CreateImage(name, frame.transform, Gold);
                line.raycastTarget = false;
                var rect = line.rectTransform;
                rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
            }
            return frame;
        }

        private static void Scenery(Transform parent, Sprite sprite, float x, float y, int scale, float alpha)
        {
            var image = UiFactory.CreateImage(sprite.name, parent, new Color(1, 1, 1, alpha));
            image.sprite = sprite; image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(sprite.rect.width * scale, sprite.rect.height * scale);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static Color DayColor(int day, bool opened) =>
            day == WinterBackgroundDay ? new Color(.73f, .86f, 1f, .6f)
            : day == ChristmasThemeDay ? new Color(.93f, .36f, .34f, .6f)
            : opened ? OpenedColor : ShutColor;

        private void BuildPickPage(Transform parent)
        {
            var page = (_pickPage = Page("PickPage", parent, true)).transform;
            _pickHeading = Label("Heading", page, "", 12, 48, 456, 24, 15);
            _pickHeading.alignment = TextAnchor.MiddleCenter; _pickHeading.fontStyle = FontStyle.Bold;
            _pickHint = Label("Hint", page, "", 12, 76, 456, 36, 12);
            _pickHint.alignment = TextAnchor.UpperCenter; _pickHint.color = Muted;
            var colors = new[]
            {
                new Color(.93f, .89f, 1f), new Color(1f, .86f, .9f), new Color(1f, .93f, .72f),
                new Color(.82f, .9f, 1f), new Color(.86f, .95f, .84f), new Color(.88f, .96f, .95f),
            };
            for (var i = 0; i < FortuneCategories.All.Length; i++)
            {
                var category = FortuneCategories.All[i];
                var button = UiFactory.CreateButton("Pick" + category, page, _view.EventFont,
                    FortuneCategories.Label(category), () => Pick(category), colors[i]);
                UiFactory.AnchorTop((RectTransform)button.transform, 16 + i * 76, 120, 72, 84);
                var label = button.GetComponentInChildren<Text>();
                label.fontSize = 13; label.color = Ink; label.alignment = TextAnchor.LowerCenter;
                label.rectTransform.offsetMin = new Vector2(0, 8);
                var icon = Icon("Icon", button.transform, 44);
                icon.sprite = _icons.TryGetValue(category, out var sprite) ? sprite : _closedSprite;
                var iconRect = icon.rectTransform;
                iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(.5f, 1);
                iconRect.anchoredPosition = new Vector2(0, -8);
            }
            var back = Festive(UiFactory.CreateButton("Back", page, _view.EventFont, "달력으로", ShowCalendar), ButtonGreen);
            UiFactory.AnchorTop((RectTransform)back.transform, 180, 300, 120, 30);
        }

        private void BuildOpeningPage(Transform parent)
        {
            var page = (_openingPage = Page("OpeningPage", parent, true)).transform;
            _bigBox = UiFactory.CreateImage("GiftBox", page, Color.white);
            _bigBox.raycastTarget = false;
            var rect = _bigBox.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1); rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(FortunePixels.Size * 7, FortunePixels.Size * 7);
            rect.anchoredPosition = new Vector2(0, -150);
            _openingStatus = Label("Status", page, "", 12, 226, 456, 40, 13);
            _openingStatus.alignment = TextAnchor.MiddleCenter;
            _retry = Festive(UiFactory.CreateButton("Retry", page, _view.EventFont, "다시 시도", () => Pick(_pendingCategory)), ButtonRed);
            UiFactory.AnchorTop((RectTransform)_retry.transform, 116, 280, 120, 30);
            _openingBack = Festive(UiFactory.CreateButton("Back", page, _view.EventFont, "달력으로", ShowCalendar), ButtonGreen);
            UiFactory.AnchorTop((RectTransform)_openingBack.transform, 244, 280, 120, 30);
        }

        private void BuildResultPage(Transform parent)
        {
            var page = (_resultPage = Page("ResultPage", parent, true)).transform;
            // Inside the cream sheet (x 8-472, from y 34): 20px margins.
            _resultHeading = Label("Heading", page, "", 20, 42, 440, 20, 13);
            _resultHeading.fontStyle = FontStyle.Bold;
            _fortuneIcon = Icon("FortuneIcon", page, 22);
            UiFactory.AnchorTop(_fortuneIcon.rectTransform, 20, 68, 22, 22);
            _fortuneHeading = Label("FortuneHeading", page, "", 48, 68, 412, 22, 14);
            _fortuneHeading.fontStyle = FontStyle.Bold; _fortuneHeading.color = Accent;
            _fortuneText = Body("Fortune", page, 98, FullTextHeight);
            var back = Festive(UiFactory.CreateButton("Back", page, _view.EventFont, "달력으로", ShowCalendar), ButtonGreen);
            UiFactory.AnchorTop((RectTransform)back.transform, 180, 320, 120, 26);

            // Reward days: a green bonus box right above 달력으로.
            _bonusButton = UiFactory.CreateButton("BonusBox", page, _view.EventFont, "", OpenBonus, Color.white);
            var bonusRect = (RectTransform)_bonusButton.transform;
            bonusRect.anchorMin = bonusRect.anchorMax = bonusRect.pivot = new Vector2(.5f, 1);
            bonusRect.sizeDelta = new Vector2(FortunePixels.Size * 2, FortunePixels.Size * 2);
            bonusRect.anchoredPosition = new Vector2(0, -BonusTop);
            _bonusButton.image.sprite = _bonusClosedSprite;
            var colors = _bonusButton.colors;
            colors.highlightedColor = new Color(1f, 1f, .85f); colors.disabledColor = Color.white;
            _bonusButton.colors = colors;
            _bonusButton.gameObject.SetActive(false);

            BuildBonusOverlay(page);
        }

        /// <summary>The bonus box opening, played over the fortune: dim sheet, box shakes, pops, the prize rises.</summary>
        private void BuildBonusOverlay(Transform page)
        {
            var overlay = UiFactory.CreateImage("BonusOverlay", page, new Color(.06f, .13f, .25f, 1f));
            UiFactory.AnchorTop(overlay.rectTransform, 8, SheetTop, 464, SheetHeight);
            _bonusOverlay = overlay.gameObject;
            var prize = new GameObject("Prize", typeof(RectTransform), typeof(RawImage));
            prize.transform.SetParent(overlay.transform, false);
            _bonusPrize = prize.GetComponent<RawImage>();
            _bonusPrize.raycastTarget = false;
            var prizeRect = _bonusPrize.rectTransform;
            prizeRect.anchorMin = prizeRect.anchorMax = prizeRect.pivot = new Vector2(.5f, 1);
            prizeRect.anchoredPosition = new Vector2(0, -26);
            _bonusBigBox = UiFactory.CreateImage("BigBonusBox", overlay.transform, Color.white);
            _bonusBigBox.raycastTarget = false;
            var boxRect = _bonusBigBox.rectTransform;
            boxRect.anchorMin = boxRect.anchorMax = new Vector2(.5f, 1); boxRect.pivot = new Vector2(.5f, .5f);
            boxRect.sizeDelta = new Vector2(FortunePixels.Size * 6, FortunePixels.Size * 6);
            boxRect.anchoredPosition = new Vector2(0, -158);
            _bonusStatus = UiFactory.CreateText("Status", overlay.transform, _view.EventFont, 13, TextAnchor.MiddleCenter, Gold, FontStyle.Bold);
            UiFactory.AnchorTop(_bonusStatus.rectTransform, 0, 212, 464, 44);
            _bonusConfirm = Festive(UiFactory.CreateButton("Confirm", overlay.transform, _view.EventFont, "확인", CloseBonus), ButtonRed);
            UiFactory.AnchorTop((RectTransform)_bonusConfirm.transform, 172, 266, 120, 28);
            _bonusOverlay.SetActive(false);
        }

        private void LoadIcons()
        {
            foreach (var category in FortuneCategories.All)
            {
                var sprite = Resources.Load<Sprite>("DOTORION/Events/Fortune/FortuneIcon" + category);
                if (sprite != null) _icons[category] = sprite;
            }
        }

        private static Image Icon(string name, Transform parent, float size)
        {
            var icon = UiFactory.CreateImage(name, parent, Color.white);
            icon.raycastTarget = false; icon.preserveAspect = true;
            icon.rectTransform.sizeDelta = new Vector2(size, size);
            return icon;
        }

        private Text Body(string name, Transform page, float y, float height)
        {
            var text = Label(name, page, "", 20, y, 440, height, 12);
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            // A fixed size: one fortune fills the sheet, so the text never has to shrink to fit.
            text.lineSpacing = 1.05f;
            return text;
        }

        private void BuildDebugReset()
        {
            if (_view.Dashboard == null) return;
            var button = UiFactory.CreateButton("FortuneDebugReset", _view.Dashboard.transform, _view.EventFont, "운세 초기화", ResetEvent);
            UiFactory.AnchorTop((RectTransform)button.transform, 378, 268, 88, 24);
            _debugResetLabel = button.GetComponentInChildren<Text>();
            _debugResetLabel.fontSize = 10;
            _debugReset = button.gameObject;
        }

        private Text Label(string name, Transform parent, string value, float x, float y, float w, float h, int size)
        {
            var label = UiFactory.CreateText(name, parent, _view.EventFont, size, TextAnchor.MiddleLeft, Ink);
            label.text = value; UiFactory.AnchorTop(label.rectTransform, x, y, w, h); return label;
        }

        // ───────────────────────────── Flow ─────────────────────────────

        private void TogglePanel() => SetPanel(!_panel.activeSelf);

        private void SetPanel(bool open)
        {
            if (open) { _view.ExitMiniModeForEvent(); _prepare?.Invoke(); ShowHome(); }
            _panel.SetActive(open);
            _window.SetEventPanelHeight(open ? PanelHeight : 0);
        }

        private void ShowHome()
        {
            if (_save.HasProfile) ShowCalendar();
            else ShowPage(_setupPage);
        }

        private void ShowPage(GameObject page)
        {
            _setupPage.SetActive(page == _setupPage);
            _calendarPage.SetActive(page == _calendarPage);
            _pickPage.SetActive(page == _pickPage);
            _openingPage.SetActive(page == _openingPage);
            _resultPage.SetActive(page == _resultPage);
        }

        private void SelectGender(string gender) { _gender = gender; PaintGender(); }

        private void PaintGender()
        {
            Festive(_male, _gender == "m" ? ButtonRed : ButtonGreen);
            Festive(_female, _gender == "f" ? ButtonRed : ButtonGreen);
        }

        private void SubmitProfile()
        {
            if (_storageBlocked) { _setupError.text = "저장소를 읽지 못해 지금은 시작할 수 없습니다."; return; }
            if (_gender == null) { _setupError.text = "성별을 골라 주세요."; return; }
            if (!FortuneCalendar.TryParseBirth(_birthInput.text, _clock(), out var birth))
            {
                _setupError.text = "생년월일 8자리를 양력으로 입력해 주세요. (1940년 이후)";
                return;
            }
            _save.gender = _gender; _save.birth = birth;
            if (!Persist()) { _save.gender = null; _save.birth = null; return; }
            _setupError.text = "";
            ShowCalendar();
        }

        private void ShowCalendar()
        {
            if (_fetching) return;
            _openedAt = -1;
            RefreshCalendar();
            ShowPage(_calendarPage);
        }

        private void RefreshCalendar()
        {
            var today = Today;
            _renderedToday = today;
            var opened = 0;
            for (var day = 1; day <= FortuneCalendar.Days; day++)
            {
                var record = _save.Find(day);
                if (record != null) opened++;
                var isToday = day == today;
                var canOpen = isToday && record == null;
                _boxes[day].sprite = record != null ? _openedSprite : canOpen ? _closedSprite : _disabledSprite;
                _cells[day].interactable = record != null || canOpen;
                _cellBackgrounds[day].color = isToday ? TodayColor : DayColor(day, record != null);
                var category = FortuneCategory.Love;
                var hasCategory = record != null && FortuneCategories.TryParse(record.category, out category);
                var icon = hasCategory && _icons.TryGetValue(category, out var sprite) ? sprite : null;
                _cellIcons[day].sprite = icon;
                _cellIcons[day].enabled = _cellIcons[day].sprite != null;
                _cellTags[day].text = hasCategory && icon == null ? FortuneCategories.Label(category).Substring(0, 2) : "";
                _boxes[day].rectTransform.anchoredPosition = new Vector2(0, 4);
            }
            _todayFrame.SetActive(today > 0);
            if (today > 0)
            {
                _todayFrame.transform.SetParent(_cells[today].transform, false);
                _todayFrame.transform.SetAsLastSibling();
            }
            var todayRecord = today > 0 ? _save.Find(today) : null;
            _calendarStatus.text = (today > 0
                    ? todayRecord == null ? "오늘(12월 " + today + "일) 상자가 기다리고 있어요!" : "오늘의 상자는 열었어요. 내일 또 만나요!"
                    : "")
                + "   열어 본 상자 " + opened + "/" + FortuneCalendar.Days;
        }

        private void OnDayClicked(int day)
        {
            var record = _save.Find(day);
            if (record != null) { ShowResult(record); return; }
            if (day != Today || _storageBlocked) return;
            _pickDay = day;
            _pickHeading.text = FortuneCalendar.DayLabel(day) + " · 오늘 무엇이 궁금한가요?";
            _pickHint.text = "여섯 가지 중 하나만 볼 수 있어요. 한 번 고르면 오늘은 바꿀 수 없어요.";
            ShowPage(_pickPage);
        }

        private async void Pick(FortuneCategory category)
        {
            if (_fetching || _pickDay <= 0 || _save.Find(_pickDay) != null) return;
            _pendingCategory = category;
            _fetching = true;
            _opened = null; _openedAt = -1;
            _openingStartedAt = Time.unscaledTime;
            _bigBox.sprite = _closedSprite;
            _openingStatus.text = FortuneCategories.Label(category) + " 상자를 여는 중…";
            _openingStatus.color = Ink;
            _retry.gameObject.SetActive(false); _openingBack.gameObject.SetActive(false);
            ShowPage(_openingPage);
            var day = _pickDay;
            try
            {
                var reading = await _client.FetchAsync(_save.gender, _save.birth, _lifetime.Token);
                if (_disposed) return;
                var expected = FortuneCalendar.Date(day).ToString("yyyy.MM.dd", System.Globalization.CultureInfo.InvariantCulture);
                // A preview clock pretends to be in December, while Naver always answers for the real today.
                if (reading.Date != expected && !_previewClock)
                    throw new FortuneUnavailableException("네이버 운세가 아직 " + day + "일 운세로 바뀌지 않았어요. 잠시 뒤에 다시 열어 주세요.");
                var record = new FortuneDay
                {
                    day = day,
                    category = category.ToString(),
                    totalTitle = category == FortuneCategory.Total ? reading.TotalTitle : null,
                    detail = reading.Text(category),
                    openedAtUtc = DateTimeOffset.UtcNow.ToString("o"),
                };
                _save.days.Add(record);
                if (!Persist()) { _save.days.Remove(record); throw new FortuneUnavailableException("운세를 저장하지 못했어요."); }
                _opened = record;
            }
            catch (OperationCanceledException) when (_disposed) { return; }
            catch (Exception e) when (!_disposed)
            {
                Debug.LogWarning("[Fortune] " + e);
                _openingStatus.text = (e is FortuneUnavailableException ? e.Message : "네이버 운세를 불러오지 못했어요. 네트워크를 확인해 주세요.")
                    + "\n상자는 열리지 않았어요.";
                _openingStatus.color = new Color(.85f, .25f, .2f);
                _retry.gameObject.SetActive(true); _openingBack.gameObject.SetActive(true);
            }
            finally { _fetching = false; }
        }

        private void ShowResult(FortuneDay record)
        {
            FortuneCategories.TryParse(record.category, out var category);
            _resultHeading.text = FortuneCalendar.DayLabel(record.day) + "의 운세";
            _fortuneHeading.text = category == FortuneCategory.Total && !string.IsNullOrEmpty(record.totalTitle)
                ? "총운 · " + record.totalTitle
                : FortuneCategories.Label(category);
            _fortuneIcon.sprite = _icons.TryGetValue(category, out var icon) ? icon : null;
            _fortuneIcon.enabled = _fortuneIcon.sprite != null;
            _fortuneHeading.rectTransform.anchoredPosition = new Vector2(_fortuneIcon.enabled ? 48 : 20, -68);
            _fortuneText.text = string.IsNullOrEmpty(record.detail) ? record.total : record.detail;
            // Reward days give up the bottom of the sheet to the bonus box.
            var reward = RewardName(record.day) != null;
            _fortuneText.rectTransform.sizeDelta = new Vector2(440, reward ? BonusTextHeight : FullTextHeight);
            _bonusRecord = reward ? record : null;
            _bonusButton.gameObject.SetActive(reward);
            PaintBonusButton();
            _bonusOverlay.SetActive(false);
            _bonusStartedAt = _bonusOpenedAt = -1;
            ShowPage(_resultPage);
        }

        // ───────────────────────────── Rewards ─────────────────────────────

        /// <summary>Opening 1 December's box gives the winter background; 25 December's gives the Christmas theme.</summary>
        public const int WinterBackgroundDay = 1, ChristmasThemeDay = 25;
        /// <summary>The theme asset's name, as <see cref="ThemeRewards"/> stores it.</summary>
        public const string ChristmasThemeName = "ChristmasSkinTheme";

        /// <summary>
        /// The Christmas theme asset may ship after the event starts: day 25 still announces it, and the unlock
        /// is recorded either way, so the theme shows up for those members as soon as a build carries it.
        /// </summary>
        private static string RewardName(int day) =>
            day == WinterBackgroundDay ? "2026년 겨울 배경" : day == ChristmasThemeDay ? "크리스마스 테마" : null;


        /// <summary>
        /// Unlocks what the opened bonus boxes give. Rewards stay after the event, like the Chiikawa background,
        /// and follow the save: an install that lost its PlayerPrefs gets them back on the next start.
        /// </summary>
        private void GrantRewards(bool announce)
        {
            if (_save.Find(WinterBackgroundDay)?.rewardClaimed == true && MainBackground.Unlock(MainBackground.Winter2026) && announce)
                _view.ShowFeedback("2026년 겨울 배경을 받았습니다. 설정의 배경에서 고를 수 있습니다.");
            if (_save.Find(ChristmasThemeDay)?.rewardClaimed == true && ThemeRewards.Unlock(ChristmasThemeName) && announce)
                _view.ShowFeedback("크리스마스 테마를 받았습니다. 설정의 테마 버튼에서 고를 수 있습니다.");
        }

        private void PaintBonusButton()
        {
            var claimed = _bonusRecord != null && _bonusRecord.rewardClaimed;
            _bonusButton.image.sprite = claimed ? _bonusOpenedSprite : _bonusClosedSprite;
            _bonusButton.interactable = _bonusRecord != null && !claimed;
            ((RectTransform)_bonusButton.transform).anchoredPosition = new Vector2(0, -BonusTop);
        }

        private void OpenBonus()
        {
            if (_bonusRecord == null || _bonusRecord.rewardClaimed || _bonusStartedAt >= 0 || _storageBlocked) return;
            _bonusStartedAt = Time.unscaledTime; _bonusOpenedAt = -1;
            _bonusBigBox.sprite = _bonusClosedSprite;
            _bonusBigBox.rectTransform.localScale = Vector3.one;
            _bonusPrize.gameObject.SetActive(false);
            _bonusStatus.text = "보너스 상자를 여는 중…";
            _bonusConfirm.gameObject.SetActive(false);
            _bonusOverlay.SetActive(true);
        }

        /// <summary>Shakes, then opens: the reward is granted and saved the moment the lid comes off.</summary>
        private void AnimateBonus()
        {
            var rect = _bonusBigBox.rectTransform;
            var elapsed = Time.unscaledTime - _bonusStartedAt;
            if (_bonusOpenedAt < 0)
            {
                rect.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(elapsed * 40) * 8 * Mathf.Min(1, elapsed * 3));
                if (elapsed < BonusShakeSeconds) return;
                rect.localRotation = Quaternion.identity;
                _bonusOpenedAt = Time.unscaledTime;
                _bonusBigBox.sprite = _bonusOpenedSprite;
                ClaimBonus();
            }
            var t = Mathf.Clamp01((Time.unscaledTime - _bonusOpenedAt) / BonusRevealSeconds);
            rect.localScale = Vector3.one * (1 + .2f * Mathf.Sin(t * Mathf.PI));
            // The prize rises out of the box with a little overshoot.
            var rise = t < .7f ? t / .7f * 1.15f : 1.15f - (t - .7f) / .3f * .15f;
            _bonusPrize.rectTransform.localScale = Vector3.one * rise;
        }

        private void ClaimBonus()
        {
            var record = _bonusRecord;
            record.rewardClaimed = true;
            if (!Persist())
            {
                record.rewardClaimed = false;
                _bonusStatus.text = "저장하지 못해 보상을 받지 못했어요.";
                _bonusConfirm.gameObject.SetActive(true);
                return;
            }
            var winter = record.day == WinterBackgroundDay;
            if (winter) MainBackground.Unlock(MainBackground.Winter2026);
            else ThemeRewards.Unlock(ChristmasThemeName);
            _bonusPrize.texture = winter ? MainBackground.Icon(MainBackground.Winter2026) : _treeSprite.texture;
            _bonusPrize.rectTransform.sizeDelta = winter ? new Vector2(64, 64) : new Vector2(FortunePixels.TreeWidth * 5, FortunePixels.TreeHeight * 5);
            _bonusPrize.rectTransform.localScale = Vector3.zero;
            _bonusPrize.gameObject.SetActive(true);
            _bonusStatus.text = winter
                ? "2026년 겨울 배경 획득!\n설정의 배경에서 고를 수 있어요"
                : "크리스마스 테마 획득!\n설정의 테마 버튼에서 고를 수 있어요";
            _bonusConfirm.gameObject.SetActive(true);
            PaintBonusButton();
        }

        private void CloseBonus()
        {
            _bonusOverlay.SetActive(false);
            _bonusStartedAt = _bonusOpenedAt = -1;
        }

        /// <summary>The unopened bonus box hops, like today's box on the calendar.</summary>
        private void AnimateBonusButton()
        {
            if (_bonusRecord == null || _bonusRecord.rewardClaimed || !_bonusButton.gameObject.activeSelf) return;
            var hop = Mathf.Round(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.6f)) * 4);
            ((RectTransform)_bonusButton.transform).anchoredPosition = new Vector2(0, -BonusTop + hop);
        }

        // ───────────────────────────── Frame ─────────────────────────────

        private void Update()
        {
            if (_save == null || _disposed) return;
            if (Application.isPlaying && !IsRunning(_clock()))
            {
                _view.ShowFeedback("도토리온 겨울맞이 이벤트가 끝났습니다.");
                Destroy(this);
                return;
            }
            // Like the Chiikawa event: the event shows only while this member is clocked in.
            var online = _isOnline == null || _isOnline();
            if (_toggle != null)
            {
                _toggle.gameObject.SetActive(online);
                _toggle.image.color = _panel.activeSelf ? new Color(1f, .9f, .62f) : Color.white;
            }
            if (_panel.activeSelf && !online) SetPanel(false);
            if (_panel.activeSelf && (_view.IsMiniModeVisible || _view.IsSettingsVisible || _view.IsStatisticsVisible
                || _view.IsAvatarPickerVisible || _view.IsDashboardVisible))
                SetPanel(false);
            if (_calendarPage.activeSelf)
            {
                if (Today != _renderedToday) RefreshCalendar();
                AnimateToday();
            }
            else if (_pickPage.activeSelf && _pickDay != Today) ShowCalendar();
            if (_openingPage.activeSelf) AnimateOpening();
            if (_resultPage.activeSelf)
            {
                if (_bonusOverlay.activeSelf && _bonusStartedAt >= 0) AnimateBonus();
                else AnimateBonusButton();
            }
            if (_panel.activeSelf) AnimateDecorations(Mathf.Min(Time.unscaledDeltaTime, .1f));
            if (_debugReset != null && _resetArmedUntil > 0 && Time.unscaledTime > _resetArmedUntil)
            { _resetArmedUntil = 0; _debugResetLabel.text = "운세 초기화"; }
        }

        /// <summary>Snow drifts down and wraps to the top; the bulbs twinkle one colour group at a time.</summary>
        private void AnimateDecorations(float delta)
        {
            for (var i = 0; i < _snowflakes.Length; i++)
            {
                var flake = _snowflakes[i];
                var position = flake.anchoredPosition;
                position.x += (_snowSpeeds[i].x + Mathf.Sin(Time.unscaledTime * .8f + i) * 6) * delta;
                position.y -= _snowSpeeds[i].y * delta;
                if (position.y < -PanelHeight) position.y = 4;
                if (position.x < -4) position.x += 484; else if (position.x > 480) position.x -= 484;
                flake.anchoredPosition = position;
            }
            var lit = Mathf.FloorToInt(Time.unscaledTime * 1.5f) % BulbColors.Length;
            for (var i = 0; i < _bulbs.Length; i++)
            {
                var color = BulbColors[i % BulbColors.Length];
                _bulbs[i].color = i % BulbColors.Length == lit ? Color.Lerp(color, Color.white, .45f) : color * new Color(.8f, .8f, .8f, 1);
            }
        }

        /// <summary>Today's unopened box bobs to invite a click.</summary>
        private void AnimateToday()
        {
            var today = _renderedToday;
            if (today <= 0 || _save.Find(today) != null) return;
            var bob = Mathf.Round(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f)) * 3);
            _boxes[today].rectTransform.anchoredPosition = new Vector2(0, 4 + bob);
        }

        /// <summary>Shakes while Naver answers (at least MinimumShakeSeconds), then pops open and shows the fortune.</summary>
        private void AnimateOpening()
        {
            var rect = _bigBox.rectTransform;
            var elapsed = Time.unscaledTime - _openingStartedAt;
            if (_opened == null)
            {
                rect.localScale = Vector3.one;
                rect.localRotation = _fetching ? Quaternion.Euler(0, 0, Mathf.Sin(elapsed * 38) * 7 * Mathf.Min(1, elapsed * 3)) : Quaternion.identity;
                return;
            }
            if (_openedAt < 0)
            {
                if (elapsed < MinimumShakeSeconds)
                {
                    rect.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(elapsed * 38) * 7);
                    return;
                }
                _openedAt = Time.unscaledTime;
                _bigBox.sprite = _openedSprite;
                rect.localRotation = Quaternion.identity;
                _openingStatus.color = Accent;
                _openingStatus.text = "짜잔! 오늘의 운세가 도착했어요";
            }
            var t = (Time.unscaledTime - _openedAt) / OpenSeconds;
            // A quick pop past full size that settles back.
            rect.localScale = Vector3.one * (1 + .25f * Mathf.Sin(Mathf.Clamp01(t * 1.6f) * Mathf.PI));
            if (t >= 1)
            {
                rect.localScale = Vector3.one;
                var record = _opened;
                _opened = null; _openedAt = -1;
                ShowResult(record);
            }
        }

        // ───────────────────────────── Storage ─────────────────────────────

        private bool Persist()
        {
            if (_storageBlocked) return false;
            try { _store.Write(_save); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _view.ShowFeedback("운세 이벤트 저장 실패: " + e.Message, true);
                return false;
            }
        }

        /// <summary>Developer dashboard: a second click within three seconds wipes the profile and every opened box.</summary>
        private void ResetEvent()
        {
            if (_fetching) return;
            if (_resetArmedUntil <= 0)
            {
                _resetArmedUntil = Time.unscaledTime + 3;
                _debugResetLabel.text = "한 번 더 누르기";
                return;
            }
            _resetArmedUntil = 0; _debugResetLabel.text = "운세 초기화";
            try { _store.Delete(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _view.Dashboard.ShowFeedback("운세 초기화 실패: " + e.Message, true);
                return;
            }
            _save = new FortuneSave(); _storageBlocked = false;
            MainBackground.Lock(MainBackground.Winter2026);
            ThemeRewards.Lock(ChristmasThemeName);
            _gender = null; _birthInput.text = ""; PaintGender();
            ShowHome();
            _view.Dashboard.ShowFeedback("운세 이벤트를 초기화했습니다.", false);
        }

        private void OnDestroy()
        {
            _disposed = true; _lifetime.Cancel();
            _client?.Dispose(); _lifetime.Dispose();
            if (_window != null) _window.SetEventPanelHeight(0);
            FortunePixels.ReleaseSprite(_frame); FortunePixels.ReleaseSprite(_frameBorder);
            FortunePixels.ReleaseSprite(_toggleIcon); FortunePixels.ReleaseSprite(_closedSprite);
            FortunePixels.ReleaseSprite(_disabledSprite); FortunePixels.ReleaseSprite(_openedSprite);
            FortunePixels.ReleaseSprite(_treeSprite); FortunePixels.ReleaseSprite(_snowflakeSprite);
            FortunePixels.ReleaseSprite(_bonusClosedSprite); FortunePixels.ReleaseSprite(_bonusOpenedSprite);
            FortunePixels.ReleaseSprite(_discSprite); FortunePixels.Release(_wireTexture);
            if (_toggle != null) FortunePixels.Release(_toggle.gameObject);
            if (_panel != null) FortunePixels.Release(_panel);
            if (_debugReset != null) FortunePixels.Release(_debugReset);
        }
    }
}
