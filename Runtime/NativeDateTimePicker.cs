using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace NativePickers
{
    /// <summary>How PickResult.Value is expressed.</summary>
    public enum TimeBase
    {
        Local,     // DateTimeKind.Local       - device time zone
        Utc,       // DateTimeKind.Utc         - picked wall-clock converted to UTC
        AsPicked   // DateTimeKind.Unspecified - exactly what the user saw on the picker
    }

    public sealed class PickResult
    {
        public bool Confirmed;          // user pressed OK / Done
        public string Error;            // non-null if the picker could not be shown
        public DateTime Value;          // converted per TimeBase
        public DateTime Picked;         // raw wall-clock value (Kind = Unspecified)
        public DateTimeOffset Offset;   // Picked + device UTC offset
        public bool Cancelled { get { return !Confirmed && Error == null; } }
        public override string ToString() { return Confirmed ? Value.ToString("o") : (Error ?? "cancelled"); }
    }

    public static class NativeDateTimePicker
    {
        /// <summary>Use the built-in uGUI picker even where a native one exists (for testing).</summary>
        public static bool ForceFallbackUi;
        /// <summary>WebGL: use the browser's own date/time input instead of the uGUI picker.</summary>
        public static bool UseBrowserPickerOnWebGL;

        internal const string ReceiverName = "NativeDateTimePicker";

        sealed class Pending
        {
            public int Id; public bool IsTime; public DateTime Initial; public TimeBase Base; public Action<PickResult> Callback;
        }

        static Pending _pending;
        static int _nextId = new System.Random().Next(1, 1 << 20);  // random start: ignores stale native results after a domain reload
        static bool _winNative;
        static GameObject _receiver;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _pending = null; _receiver = null; _winNative = false; }

        // ---------------------------------------------------------------- public API

        public static void PickDate(Action<PickResult> onResult, DateTime? initial = null, DateTime? min = null, DateTime? max = null, TimeBase output = TimeBase.Local)
        {
            Begin(false, onResult, initial, min, max, -1, output);
        }

        /// <param name="use24Hour">null = follow the device setting.</param>
        public static void PickTime(Action<PickResult> onResult, DateTime? initial = null, bool? use24Hour = null, TimeBase output = TimeBase.Local)
        {
            Begin(true, onResult, initial, null, null, use24Hour.HasValue ? (use24Hour.Value ? 1 : 0) : -1, output);
        }

        /// <summary>Convenience: date picker, then time picker.</summary>
        public static void PickDateTime(Action<PickResult> onResult, DateTime? initial = null, DateTime? min = null, DateTime? max = null, bool? use24Hour = null, TimeBase output = TimeBase.Local)
        {
            DateTime start = ToWallClock(initial ?? DateTime.Now);
            PickDate(d =>
            {
                if (!d.Confirmed) { onResult(d); return; }
                PickTime(t => onResult(t), d.Picked.Date + start.TimeOfDay, use24Hour, output);
            }, start, min, max, TimeBase.AsPicked);
        }

        public static Task<PickResult> PickDateAsync(DateTime? initial = null, DateTime? min = null, DateTime? max = null, TimeBase output = TimeBase.Local)
        {
            var tcs = new TaskCompletionSource<PickResult>();
            PickDate(r => tcs.TrySetResult(r), initial, min, max, output);
            return tcs.Task;
        }

        public static Task<PickResult> PickTimeAsync(DateTime? initial = null, bool? use24Hour = null, TimeBase output = TimeBase.Local)
        {
            var tcs = new TaskCompletionSource<PickResult>();
            PickTime(r => tcs.TrySetResult(r), initial, use24Hour, output);
            return tcs.Task;
        }

        public static Task<PickResult> PickDateTimeAsync(DateTime? initial = null, DateTime? min = null, DateTime? max = null, bool? use24Hour = null, TimeBase output = TimeBase.Local)
        {
            var tcs = new TaskCompletionSource<PickResult>();
            PickDateTime(r => tcs.TrySetResult(r), initial, min, max, use24Hour, output);
            return tcs.Task;
        }

        // ---------------------------------------------------------------- core

        static void Begin(bool isTime, Action<PickResult> cb, DateTime? initial, DateTime? min, DateTime? max, int is24, TimeBase output)
        {
            if (cb == null) throw new ArgumentNullException("onResult");
            if (_pending != null) { cb(new PickResult { Error = "Another picker is already open." }); return; }

            DateTime init = ToWallClock(initial ?? DateTime.Now);
            DateTime? mn = min.HasValue ? ToWallClock(min.Value) : (DateTime?)null;
            DateTime? mx = max.HasValue ? ToWallClock(max.Value) : (DateTime?)null;
            if (!isTime)
            {
                if (mn.HasValue && init.Date < mn.Value.Date) init = mn.Value;
                if (mx.HasValue && init.Date > mx.Value.Date) init = mx.Value;
            }

            var p = new Pending { Id = _nextId++, IsTime = isTime, Initial = init, Base = output, Callback = cb };
            _pending = p;
            EnsureReceiver();

            string csv = BuildCsv(p.Id, isTime, init, mn, mx, is24);
            if (!TryShowNative(csv))
                ShowFallback(p.Id, isTime, init, mn, mx, is24);
        }

        // csv: id|kind(0 date,1 time)|y|m|d|h|mi|is24(-1/0/1)|hasMin|y|m|d|hasMax|y|m|d
        static string BuildCsv(int id, bool isTime, DateTime i, DateTime? min, DateTime? max, int is24)
        {
            Func<DateTime?, string> f = d => d.HasValue
                ? string.Format(CultureInfo.InvariantCulture, "1|{0}|{1}|{2}", d.Value.Year, d.Value.Month, d.Value.Day)
                : "0|0|0|0";
            return string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}",
                id, isTime ? 1 : 0, i.Year, i.Month, i.Day, i.Hour, i.Minute, is24, f(min), f(max));
        }

        static void ShowFallback(int id, bool isTime, DateTime init, DateTime? mn, DateTime? mx, int is24)
        {
            NativeDateTimePickerUI.Show(id, isTime, init, mn, mx, is24, (rid, ok, v) =>
                Handle(ok
                    ? string.Format(CultureInfo.InvariantCulture, "{0}|ok|{1}|{2}|{3}|{4}|{5}", rid, v.Year, v.Month, v.Day, v.Hour, v.Minute)
                    : rid + "|cancel"));
        }

        // payload: id|ok|y|m|d|h|mi   or   id|cancel   or   id|error|message
        internal static void Handle(string payload)
        {
            var p = _pending;
            if (p == null || string.IsNullOrEmpty(payload)) return;
            string[] a = payload.Split('|');
            int id;
            if (a.Length < 2 || !int.TryParse(a[0], out id) || id != p.Id) return;
            _pending = null;
            StopWinPolling();

            PickResult r;
            if (a[1] == "ok" && a.Length >= 7)
            {
                DateTime picked;
                if (p.IsTime)
                    picked = p.Initial.Date.AddHours(I(a[5])).AddMinutes(I(a[6]));
                else
                    picked = new DateTime(I(a[2]), I(a[3]), I(a[4]), 0, 0, 0, DateTimeKind.Unspecified);
                r = MakeResult(picked, p.Base);
            }
            else if (a[1] == "cancel") r = new PickResult();
            else r = new PickResult { Error = a.Length > 2 ? a[2] : "Unknown error" };

            try { p.Callback(r); } catch (Exception e) { Debug.LogException(e); }
        }

        static int I(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }

        static PickResult MakeResult(DateTime picked, TimeBase b)
        {
            picked = DateTime.SpecifyKind(picked, DateTimeKind.Unspecified);
            TimeSpan off = OffsetFor(picked);
            DateTime v;
            if (b == TimeBase.Utc) v = DateTime.SpecifyKind(picked - off, DateTimeKind.Utc);
            else if (b == TimeBase.Local) v = DateTime.SpecifyKind(picked, DateTimeKind.Local);
            else v = picked;
            return new PickResult { Confirmed = true, Picked = picked, Value = v, Offset = new DateTimeOffset(picked, off) };
        }

        static DateTime ToWallClock(DateTime d)
        {
            if (d.Kind == DateTimeKind.Utc) d = d.ToLocalTime();
            return DateTime.SpecifyKind(d, DateTimeKind.Unspecified);
        }

        static void EnsureReceiver()
        {
            if (_receiver != null) return;
            _receiver = new GameObject(ReceiverName);
            _receiver.hideFlags = HideFlags.HideInHierarchy;
            UnityEngine.Object.DontDestroyOnLoad(_receiver);
            _receiver.AddComponent<NativeDateTimePickerReceiver>();
        }

        // ---------------------------------------------------------------- platform glue

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void _NDTP_Show(string csv);
#elif UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
        delegate void NativeCb(IntPtr utf8);
        static readonly NativeCb _macCb = MacCallback;
        [DllImport("NDTP")] static extern void NDTP_SetCallback(NativeCb cb);
        [DllImport("NDTP")] static extern void NDTP_Show(string csv);
        [AOT.MonoPInvokeCallback(typeof(NativeCb))]
        static void MacCallback(IntPtr p) { Handle(Marshal.PtrToStringAnsi(p)); }
#elif UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int NDTP_WebShow(string csv);
        [DllImport("__Internal")] static extern int NDTP_WebTzOffset(int y, int m, int d, int h, int mi);
#elif UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        [DllImport("NDTP")] static extern void NDTP_Show(string csv);
        [DllImport("NDTP")] static extern int NDTP_Poll(byte[] buf, int cap);
        static readonly byte[] _pollBuf = new byte[256];
#endif

        static TimeSpan OffsetFor(DateTime picked)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // IL2CPP WebGL reports TimeZoneInfo.Local as UTC, so ask the browser.
            return TimeSpan.FromMinutes(-NDTP_WebTzOffset(picked.Year, picked.Month, picked.Day, picked.Hour, picked.Minute));
#else
            return TimeZoneInfo.Local.GetUtcOffset(picked);
#endif
        }

        static bool TryShowNative(string csv)
        {
            if (ForceFallbackUi) return false;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.abhiwan.ndtp.PickerBridge"))
                {
                    bridge.CallStatic("show", activity, csv);
                    return true;
                }
            }
            catch (Exception e) { Debug.LogWarning("[NativeDateTimePicker] Android picker unavailable, using fallback UI: " + e.Message); return false; }
#elif UNITY_IOS && !UNITY_EDITOR
            try { _NDTP_Show(csv); return true; }
            catch (Exception e) { Debug.LogWarning("[NativeDateTimePicker] iOS picker unavailable, using fallback UI: " + e.Message); return false; }
#elif UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
            try { NDTP_SetCallback(_macCb); NDTP_Show(csv); return true; }
            catch (DllNotFoundException) { Debug.LogWarning("[NativeDateTimePicker] NDTP.bundle not found (run Native~/macOS/build_macos.sh). Using fallback UI."); return false; }
            catch (EntryPointNotFoundException) { return false; }
#elif UNITY_WEBGL && !UNITY_EDITOR
            if (!UseBrowserPickerOnWebGL) return false;
            try { return NDTP_WebShow(csv) == 1; }
            catch (Exception) { return false; }
#elif UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            try
            {
                while (NDTP_Poll(_pollBuf, _pollBuf.Length) > 0) { }   // drop stale results
                NDTP_Show(csv);
                _winNative = true;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.update -= Poll;
                UnityEditor.EditorApplication.update += Poll;
#endif
                return true;
            }
            catch (DllNotFoundException) { Debug.LogWarning("[NativeDateTimePicker] NDTP.dll not found (run the 'Build native plugins' GitHub workflow). Using fallback UI."); return false; }
            catch (EntryPointNotFoundException) { return false; }
#else
            return false;
#endif
        }

        static void StopWinPolling()
        {
            _winNative = false;
#if UNITY_EDITOR_WIN
            UnityEditor.EditorApplication.update -= Poll;
#endif
        }

        /// <summary>Windows native results arrive from the dialog thread; this hands them to the main thread.</summary>
        internal static void Poll()
        {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
            if (!_winNative) return;
            try
            {
                int n;
                while (_pending != null && (n = NDTP_Poll(_pollBuf, _pollBuf.Length)) > 0)
                    Handle(Encoding.ASCII.GetString(_pollBuf, 0, n));
            }
            catch (Exception e) { Debug.LogException(e); StopWinPolling(); }
#endif
        }
    }
}
