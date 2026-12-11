using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NativePickers
{
    /// <summary>
    /// Code-built uGUI picker (no prefabs). Used on Windows, WebGL, Linux, Editor (non-mac),
    /// and as a fallback anywhere the native picker is missing.
    /// </summary>
    internal sealed class NativeDateTimePickerUI : MonoBehaviour
    {
        static readonly Color Ink = new Color32(0x2B, 0x2B, 0x2B, 255);
        static readonly Color Soft = new Color32(0xF1, 0xF1, 0xF1, 255);
        static readonly Color Muted = new Color32(0xB4, 0xB4, 0xB4, 255);
        static readonly Color Clear = new Color(0, 0, 0, 0);
        const float RO = 105f, RI = 68f, DialSize = 260f;

        static int _users;
        static GameObject _eventSystem;

        enum DateView { Days, Months, Years }
        struct DialLabel { public Text Text; public int Value; }

        int _id; bool _isTime, _is24;
        DateTime _date; DateTime? _min, _max;
        int _h, _m; bool _minuteMode;
        int _minTotal = -1;   // earliest allowed minute-of-day (time picker), -1 = none
        DateView _view = DateView.Days;
        int _viewYear, _viewMonth, _yearPage;
        Action<int, bool, DateTime> _done;

        RectTransform _card; Font _font; Sprite _round, _circle;
        readonly List<Texture2D> _textures = new List<Texture2D>();
        readonly List<DialLabel> _labels = new List<DialLabel>();
        Text _hourTxt, _minTxt, _amTxt, _pmTxt;
        Image _hourBox, _minBox, _amBox, _pmBox, _hand, _tip;
        RectTransform _dial, _labelRoot;

        // ------------------------------------------------------------ entry

        public static void Show(int id, bool isTime, DateTime initial, DateTime? min, DateTime? max, int is24, Action<int, bool, DateTime> done)
        {
            var go = new GameObject("[NativeDateTimePicker UI]");
            DontDestroyOnLoad(go);
            go.AddComponent<NativeDateTimePickerUI>().Init(id, isTime, initial, min, max, is24, done);
        }

        void Init(int id, bool isTime, DateTime initial, DateTime? min, DateTime? max, int is24, Action<int, bool, DateTime> done)
        {
            _users++;
            _id = id; _isTime = isTime; _min = min; _max = max; _done = done;
            _date = initial.Date; _h = initial.Hour; _m = initial.Minute;
            _minTotal = (isTime && min.HasValue) ? min.Value.Hour * 60 + min.Value.Minute : -1;
            _viewYear = _date.Year; _viewMonth = _date.Month;
            _is24 = is24 == 1 || (is24 == -1 && !CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains("t"));
            Build();
        }

        void OnDestroy()
        {
            _users--;
            if (_users <= 0) { _users = 0; if (_eventSystem != null) Destroy(_eventSystem); _eventSystem = null; }
            foreach (var t in _textures) if (t != null) Destroy(t);
            if (_round != null) Destroy(_round);
            if (_circle != null) Destroy(_circle);
        }

        void Finish(bool ok)
        {
            var cb = _done; if (cb == null) return; _done = null;
            DateTime v = _isTime ? new DateTime(2000, 1, 1, _h, _m, 0) : _date.Date;
            Destroy(gameObject);
            cb(_id, ok, v);
        }

        // ------------------------------------------------------------ skeleton

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || _eventSystem != null) return;
#if UNITY_2023_1_OR_NEWER
            if (FindFirstObjectByType<EventSystem>() != null) return;
#else
            if (FindObjectOfType<EventSystem>() != null) return;
#endif
            _eventSystem = new GameObject("EventSystem (NativeDateTimePicker)", typeof(EventSystem));
            DontDestroyOnLoad(_eventSystem);
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var im = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (im != null) _eventSystem.AddComponent(im); else _eventSystem.AddComponent<StandaloneInputModule>();
#else
            _eventSystem.AddComponent<StandaloneInputModule>();
#endif
        }

        void Build()
        {
            EnsureEventSystem();
#if UNITY_2022_2_OR_NEWER
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            _round = MakeSprite(64, 16, true);
            _circle = MakeSprite(64, 32, false);

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1280, 720);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            sc.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            var dim = Img(transform, "dim", null, new Color(0, 0, 0, 0.5f), false);
            Fill(dim.rectTransform);
            Click(dim, () => Finish(false), false);

            var card = Img(transform, "card", _round, Color.white, true);
            _card = card.rectTransform;
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            _card.anchoredPosition = Vector2.zero;

            if (_isTime) BuildTime(); else BuildDate();
        }

        void ClearCard()
        {
            for (int i = _card.childCount - 1; i >= 0; i--) Destroy(_card.GetChild(i).gameObject);
        }

        void SizeCard(float w, float h) { _card.sizeDelta = new Vector2(w, h); }

        // ------------------------------------------------------------ DATE

        void BuildDate()
        {
            ClearCard(); SizeCard(360, 410);
            var fi = CultureInfo.CurrentCulture.DateTimeFormat;

            Btn(_card, "\u2039", 28, Clear, Ink, 12, 12, 44, 40, () => Nav(-1), false);
            Btn(_card, fi.AbbreviatedMonthNames[_viewMonth - 1], 16, Soft, Ink, 70, 12, 110, 40,
                () => { _view = _view == DateView.Months ? DateView.Days : DateView.Months; BuildDate(); }, false);
            Btn(_card, _viewYear.ToString(CultureInfo.InvariantCulture), 16, Soft, Ink, 188, 12, 100, 40,
                () => { if (_view != DateView.Years) _yearPage = _viewYear - _viewYear % 20; _view = _view == DateView.Years ? DateView.Days : DateView.Years; BuildDate(); }, false);
            Btn(_card, "\u203A", 28, Clear, Ink, 304, 12, 44, 40, () => Nav(1), false);

            if (_view == DateView.Days) BuildDays(fi);
            else if (_view == DateView.Months) BuildMonths(fi);
            else BuildYears();

            Btn(_card, "Cancel", 16, Clear, Ink, 360 - 16 - 64 - 8 - 84, 358, 84, 40, () => Finish(false), false);
            Btn(_card, "OK", 16, Clear, Ink, 360 - 16 - 64, 358, 64, 40, () => Finish(true), false);
        }

        void BuildDays(DateTimeFormatInfo fi)
        {
            float cw = (360 - 32) / 7f;
            for (int c = 0; c < 7; c++)
            {
                var t = Txt(_card, fi.GetShortestDayName((DayOfWeek)c), 13, Muted);
                Place(t.rectTransform, 16 + c * cw, 62, cw, 22);
            }
            var first = new DateTime(_viewYear, _viewMonth, 1);
            int offset = (int)first.DayOfWeek;
            for (int i = 0; i < 42; i++)
            {
                DateTime d = first.AddDays(i - offset);
                bool inMonth = d.Month == _viewMonth;
                bool sel = d.Date == _date.Date;
                bool ok = (!_min.HasValue || d.Date >= _min.Value.Date) && (!_max.HasValue || d.Date <= _max.Value.Date);
                Color bg = sel ? Ink : (d.Date == NativeDateTimePicker.LocalNow.Date ? Soft : Clear);
                Color fg = sel ? Color.white : (!ok || !inMonth ? Muted : Ink);
                DateTime picked = d;
                var b = Btn(_card, d.Day.ToString(CultureInfo.InvariantCulture), 16, bg, fg,
                    16 + (i % 7) * cw + 3, 88 + (i / 7) * 42, cw - 6, 38,
                    () => { _date = picked; _viewYear = picked.Year; _viewMonth = picked.Month; BuildDate(); }, false);
                b.interactable = ok;
            }
        }

        void BuildMonths(DateTimeFormatInfo fi)
        {
            for (int i = 0; i < 12; i++)
            {
                int mo = i + 1;
                bool sel = mo == _viewMonth;
                Btn(_card, fi.AbbreviatedMonthNames[i], 16, sel ? Ink : Soft, sel ? Color.white : Ink,
                    16 + (i % 3) * 110, 72 + (i / 3) * 68, 104, 60,
                    () => { _viewMonth = mo; _view = DateView.Days; BuildDate(); }, false);
            }
        }

        void BuildYears()
        {
            for (int i = 0; i < 20; i++)
            {
                int y = _yearPage + i;
                if (y < 1 || y > 9999) continue;
                bool sel = y == _viewYear;
                Btn(_card, y.ToString(CultureInfo.InvariantCulture), 15, sel ? Ink : Soft, sel ? Color.white : Ink,
                    16 + (i % 4) * 83, 72 + (i / 4) * 56, 77, 50,
                    () => { _viewYear = y; _view = DateView.Days; BuildDate(); }, false);
            }
        }

        void Nav(int dir)
        {
            try
            {
                if (_view == DateView.Days) { var d = new DateTime(_viewYear, _viewMonth, 1).AddMonths(dir); _viewYear = d.Year; _viewMonth = d.Month; }
                else if (_view == DateView.Months) _viewYear = Mathf.Clamp(_viewYear + dir, 1, 9999);
                else _yearPage = Mathf.Clamp(_yearPage + 20 * dir, 0, 9980);
            }
            catch (ArgumentOutOfRangeException) { }
            BuildDate();
        }

        // ------------------------------------------------------------ TIME

        void BuildTime()
        {
            ClearCard(); SizeCard(340, 476);
            const float W = 340;
            var title = Txt(_card, "Select time", 13, Ink, TextAnchor.MiddleLeft);
            Place(title.rectTransform, 24, 18, 200, 20);

            float boxW = 104, colonW = 24, ampmW = 54, gap = 12;
            float total = boxW * 2 + colonW + (_is24 ? 0 : gap + ampmW);
            float x = (W - total) / 2f;

            _hourBox = Img(_card, "hour", _round, Soft, true); Place(_hourBox.rectTransform, x, 44, boxW, 76);
            _hourTxt = Txt(_hourBox.transform, "", 44, Ink); Fill(_hourTxt.rectTransform);
            Click(_hourBox, () => SetMinuteMode(false), true);

            var colon = Txt(_card, ":", 44, Ink); Place(colon.rectTransform, x + boxW, 40, colonW, 76);

            _minBox = Img(_card, "min", _round, Soft, true); Place(_minBox.rectTransform, x + boxW + colonW, 44, boxW, 76);
            _minTxt = Txt(_minBox.transform, "", 44, Ink); Fill(_minTxt.rectTransform);
            Click(_minBox, () => SetMinuteMode(true), true);

            if (!_is24)
            {
                float ax = x + total - ampmW;
                _amBox = Img(_card, "am", _round, Soft, true); Place(_amBox.rectTransform, ax, 44, ampmW, 36);
                _amTxt = Txt(_amBox.transform, "AM", 15, Ink); Fill(_amTxt.rectTransform);
                Click(_amBox, () => SetPm(false), true);
                _pmBox = Img(_card, "pm", _round, Soft, true); Place(_pmBox.rectTransform, ax, 84, ampmW, 36);
                _pmTxt = Txt(_pmBox.transform, "PM", 15, Ink); Fill(_pmTxt.rectTransform);
                Click(_pmBox, () => SetPm(true), true);
            }

            var dialImg = Img(_card, "dial", _circle, Soft, false);
            _dial = dialImg.rectTransform;
            _dial.anchorMin = _dial.anchorMax = new Vector2(0, 1);
            _dial.pivot = new Vector2(0.5f, 0.5f);
            _dial.anchoredPosition = new Vector2(W / 2f, -(140 + DialSize / 2f));
            _dial.sizeDelta = new Vector2(DialSize, DialSize);
            AddDialEvents(dialImg.gameObject);

            _hand = Img(_dial, "hand", null, Ink, false); _hand.raycastTarget = false;
            _hand.rectTransform.anchorMin = _hand.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _hand.rectTransform.pivot = new Vector2(0.5f, 0f);
            _hand.rectTransform.anchoredPosition = Vector2.zero;
            var dot = Img(_dial, "dot", _circle, Ink, false); dot.raycastTarget = false;
            AtCenter(dot.rectTransform, Vector2.zero, 10, 10);
            _tip = Img(_dial, "tip", _circle, Ink, false); _tip.raycastTarget = false;
            _tip.rectTransform.anchorMin = _tip.rectTransform.anchorMax = _tip.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _tip.rectTransform.sizeDelta = new Vector2(40, 40);

            BuildDialLabels();
            RefreshTime();
            UpdateDial();

            Btn(_card, "Cancel", 16, Clear, Ink, W - 16 - 64 - 8 - 84, 424, 84, 40, () => Finish(false), false);
            Btn(_card, "OK", 16, Clear, Ink, W - 16 - 64, 424, 64, 40, () => Finish(true), false);
        }

        void SetMinuteMode(bool minute)
        {
            if (_minuteMode == minute) return;
            _minuteMode = minute;
            BuildDialLabels(); RefreshTime(); UpdateDial();
        }

        void SetPm(bool pm)
        {
            if (pm && _h < 12) _h += 12; else if (!pm && _h >= 12) _h -= 12;
            ClampTime();
            RefreshTime(); UpdateDial();
        }

        /// <summary>Snap to the earliest allowed time when the user picks something before it.</summary>
        void ClampTime()
        {
            if (_minTotal < 0) return;
            int minH = _minTotal / 60, minM = _minTotal % 60;
            if (_h < minH) { _h = minH; _m = Mathf.Max(_m, minM); }
            else if (_h == minH && _m < minM) _m = minM;
        }

        bool LabelValid(int value)
        {
            if (_minTotal < 0) return true;
            if (_minuteMode) return _h * 60 + value >= _minTotal;
            int h24 = _is24 ? value : (value % 12) + (_h >= 12 ? 12 : 0);
            return h24 >= _minTotal / 60;
        }

        void BuildDialLabels()
        {
            if (_labelRoot != null) Destroy(_labelRoot.gameObject);
            _labels.Clear();
            var rootGo = new GameObject("labels", typeof(RectTransform));
            _labelRoot = rootGo.GetComponent<RectTransform>();
            _labelRoot.SetParent(_dial, false);
            Fill(_labelRoot);

            for (int k = 0; k < 12; k++)
            {
                float rad = k * 30f * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
                if (_minuteMode)
                    AddLabel(k * 5, (k * 5).ToString(CultureInfo.InvariantCulture), dir * RO, 17);
                else
                {
                    AddLabel(k == 0 ? 12 : k, (k == 0 ? 12 : k).ToString(CultureInfo.InvariantCulture), dir * RO, 17);
                    if (_is24)
                    {
                        int v = k == 0 ? 0 : k + 12;
                        AddLabel(v, v.ToString("00", CultureInfo.InvariantCulture), dir * RI, 14);
                    }
                }
            }
            UpdateDial();
        }

        void AddLabel(int value, string text, Vector2 pos, int size)
        {
            var t = Txt(_labelRoot, text, size, Ink);
            AtCenter(t.rectTransform, pos, 40, 40);
            _labels.Add(new DialLabel { Text = t, Value = value });
        }

        void RefreshTime()
        {
            int dh = _is24 ? _h : (_h % 12 == 0 ? 12 : _h % 12);
            _hourTxt.text = dh.ToString("00", CultureInfo.InvariantCulture);
            _minTxt.text = _m.ToString("00", CultureInfo.InvariantCulture);
            Style(_hourBox, _hourTxt, !_minuteMode);
            Style(_minBox, _minTxt, _minuteMode);
            if (!_is24)
            {
                bool pm = _h >= 12;
                Style(_amBox, _amTxt, !pm);
                Style(_pmBox, _pmTxt, pm);
                if (_minTotal >= 12 * 60) _amTxt.color = Muted;   // every AM time is in the past
            }
        }

        static void Style(Image box, Text txt, bool on)
        {
            box.color = on ? Ink : Soft;
            txt.color = on ? Color.white : Ink;
        }

        void UpdateDial()
        {
            if (_hand == null || _labels == null) return;
            float angle, r;
            if (_minuteMode) { angle = _m * 6f; r = RO; }
            else { angle = (_h % 12) * 30f; r = (_is24 && (_h == 0 || _h > 12)) ? RI : RO; }

            _hand.rectTransform.sizeDelta = new Vector2(2, r);
            _hand.rectTransform.localRotation = Quaternion.Euler(0, 0, -angle);
            float rad = angle * Mathf.Deg2Rad;
            _tip.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(rad) * r, Mathf.Cos(rad) * r);

            int cur = _minuteMode ? _m : (_is24 ? _h : (_h % 12 == 0 ? 12 : _h % 12));
            foreach (var l in _labels) l.Text.color = l.Value == cur ? Color.white : (LabelValid(l.Value) ? Ink : Muted);
        }

        void AddDialEvents(GameObject go)
        {
            var tr = go.AddComponent<EventTrigger>();
            Action<EventTriggerType, bool> add = (type, release) =>
            {
                var e = new EventTrigger.Entry { eventID = type };
                e.callback.AddListener(d => OnDial((PointerEventData)d, release));
                tr.triggers.Add(e);
            };
            add(EventTriggerType.PointerDown, false);
            add(EventTriggerType.Drag, false);
            add(EventTriggerType.PointerUp, true);
        }

        void OnDial(PointerEventData e, bool release)
        {
            if (release)
            {
                if (!_minuteMode) SetMinuteMode(true);   // hour chosen -> go to minutes
                return;
            }
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_dial, e.position, e.pressEventCamera, out local)) return;
            float dist = local.magnitude;
            if (dist < 12f) return;
            float ang = Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg;
            if (ang < 0) ang += 360f;

            if (_minuteMode) _m = Mathf.RoundToInt(ang / 6f) % 60;
            else
            {
                int k = Mathf.RoundToInt(ang / 30f) % 12;
                if (_is24)
                {
                    bool inner = dist < DialSize / 2f * 0.66f;
                    _h = inner ? (k == 0 ? 0 : k + 12) : (k == 0 ? 12 : k);
                }
                else
                {
                    int v = k == 0 ? 12 : k;
                    _h = (v % 12) + (_h >= 12 ? 12 : 0);
                }
            }
            ClampTime();
            RefreshTime(); UpdateDial();
        }

        // ------------------------------------------------------------ widgets

        Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var im = go.GetComponent<Image>();
            im.sprite = sprite; im.color = color;
            im.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            return im;
        }

        Text Txt(Transform parent, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = _font; t.text = s; t.fontSize = size; t.color = c; t.alignment = a;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        Button Btn(Transform parent, string label, int size, Color bg, Color fg, float x, float y, float w, float h, Action onClick, bool circle)
        {
            var im = Img(parent, "btn", circle ? _circle : _round, bg, !circle);
            Place(im.rectTransform, x, y, w, h);
            var b = Click(im, onClick, false);
            var t = Txt(im.transform, label, size, fg);
            Fill(t.rectTransform);
            return b;
        }

        static Button Click(Graphic g, Action a, bool noTint)
        {
            var b = g.gameObject.AddComponent<Button>();
            b.targetGraphic = g;
            if (noTint) b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => a());
            return b;
        }

        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static void AtCenter(RectTransform rt, Vector2 pos, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(w, h);
        }

        static void Fill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        Sprite MakeSprite(int size, float radius, bool sliced)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float h = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - h) - (h - radius), 0f);
                    float qy = Mathf.Max(Mathf.Abs(y + 0.5f - h) - (h - radius), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _textures.Add(tex);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero);
        }
    }
}
