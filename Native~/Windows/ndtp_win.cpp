// NDTP - native Windows date/time picker (Win32 common controls).
// The dialog runs on its own thread so Unity keeps rendering; results are queued and
// fetched from the Unity main thread with NDTP_Poll().
#ifndef UNICODE
#define UNICODE
#endif
#ifndef _UNICODE
#define _UNICODE
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <commctrl.h>

#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <deque>
#include <mutex>
#include <string>
#include <thread>
#include <vector>

#pragma comment(lib, "comctl32.lib")
#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
// Visual styles (comctl32 v6) for the controls; activated through an activation context below.
#pragma comment(linker, "\"/manifestdependency:type='win32' name='Microsoft.Windows.Common-Controls' version='6.0.0.0' processorArchitecture='*' publicKeyToken='6595b64144ccf1df' language='*'\"")

namespace {

const wchar_t kClass[] = L"NDTPPickerWindow";
HMODULE g_module = nullptr;
std::mutex g_mutex;
std::deque<std::string> g_results;
HWND g_open = nullptr;

struct Request {
    std::string id;
    bool isTime = false;
    int y = 2000, m = 1, d = 1, h = 0, mi = 0;
    int is24 = -1;
    bool hasMin = false, hasMax = false;
    int minY = 0, minM = 0, minD = 0, maxY = 0, maxM = 0, maxD = 0;
    int minH = 0, minMi = 0;   // earliest time on the picked day (time picker)
    HWND owner = nullptr;
};

struct State {
    Request req;
    HWND ctl = nullptr;
    HFONT font = nullptr;
    HFONT bigFont = nullptr;
    bool sent = false;
};

std::vector<std::string> Split(const std::string& s, char sep) {
    std::vector<std::string> out;
    size_t start = 0;
    for (;;) {
        size_t p = s.find(sep, start);
        if (p == std::string::npos) { out.push_back(s.substr(start)); break; }
        out.push_back(s.substr(start, p - start));
        start = p + 1;
    }
    return out;
}

void Push(const std::string& s) {
    std::lock_guard<std::mutex> lock(g_mutex);
    g_results.push_back(s);
}

SYSTEMTIME MakeST(int y, int m, int d, int h, int mi) {
    SYSTEMTIME s = {};
    s.wYear = (WORD)y; s.wMonth = (WORD)m; s.wDay = (WORD)d;
    s.wHour = (WORD)h; s.wMinute = (WORD)mi;
    return s;
}

// Time picker with a minimum: refuse OK (and reset the control) if the chosen time is earlier.
bool Accept(State* st) {
    if (!st->req.isTime || !st->req.hasMin) return true;
    SYSTEMTIME t = {};
    DateTime_GetSystemtime(st->ctl, &t);
    if ((int)t.wHour * 60 + (int)t.wMinute >= st->req.minH * 60 + st->req.minMi) return true;
    SYSTEMTIME lo = MakeST(st->req.y, st->req.m, st->req.d, st->req.minH, st->req.minMi);
    DateTime_SetSystemtime(st->ctl, GDT_VALID, &lo);
    MessageBeep(MB_ICONEXCLAMATION);
    return false;
}

void Finish(State* st, HWND hwnd, bool ok) {
    if (!st->sent) {
        st->sent = true;
        if (ok) {
            SYSTEMTIME t = {};
            char buf[128];
            if (st->req.isTime) {
                DateTime_GetSystemtime(st->ctl, &t);
                snprintf(buf, sizeof buf, "%s|ok|%d|%d|%d|%d|%d", st->req.id.c_str(),
                         st->req.y, st->req.m, st->req.d, (int)t.wHour, (int)t.wMinute);
            } else {
                MonthCal_GetCurSel(st->ctl, &t);
                snprintf(buf, sizeof buf, "%s|ok|%d|%d|%d|0|0", st->req.id.c_str(),
                         (int)t.wYear, (int)t.wMonth, (int)t.wDay);
            }
            Push(buf);
        } else {
            Push(st->req.id + "|cancel");
        }
    }
    DestroyWindow(hwnd);
}

LRESULT CALLBACK WndProc(HWND h, UINT msg, WPARAM w, LPARAM l) {
    State* st = reinterpret_cast<State*>(GetWindowLongPtrW(h, GWLP_USERDATA));
    switch (msg) {
    case WM_COMMAND:
        if (st && LOWORD(w) == IDOK && !Accept(st)) return 0;
        if (st && (LOWORD(w) == IDOK || LOWORD(w) == IDCANCEL)) { Finish(st, h, LOWORD(w) == IDOK); return 0; }
        break;
    case WM_CLOSE:
        if (st) { Finish(st, h, false); return 0; }
        break;
    case DM_GETDEFID:
        return MAKELONG(IDOK, DC_HASDEFID);
    case WM_DESTROY: {
        std::lock_guard<std::mutex> lock(g_mutex);
        if (g_open == h) g_open = nullptr;
        PostQuitMessage(0);
        return 0;
    }
    }
    return DefWindowProcW(h, msg, w, l);
}

void DialogThread(Request req) {
    // comctl32 v6 look
    ACTCTXW ac = {};
    ac.cbSize = sizeof(ac);
    ac.dwFlags = ACTCTX_FLAG_HMODULE_VALID | ACTCTX_FLAG_RESOURCE_NAME_VALID;
    ac.hModule = g_module;
    ac.lpResourceName = MAKEINTRESOURCEW(2);
    HANDLE ctx = CreateActCtxW(&ac);
    ULONG_PTR cookie = 0;
    bool active = false;
    if (ctx != INVALID_HANDLE_VALUE) active = ActivateActCtx(ctx, &cookie) != FALSE;

    INITCOMMONCONTROLSEX icc = { sizeof(icc), ICC_DATE_CLASSES };
    InitCommonControlsEx(&icc);

    static std::once_flag once;
    std::call_once(once, [] {
        WNDCLASSEXW wc = {};
        wc.cbSize = sizeof(wc);
        wc.lpfnWndProc = WndProc;
        wc.hInstance = g_module;
        wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
        wc.hbrBackground = (HBRUSH)(COLOR_BTNFACE + 1);
        wc.lpszClassName = kClass;
        RegisterClassExW(&wc);
    });

    State st;
    st.req = req;

    UINT dpi = req.owner ? GetDpiForWindow(req.owner) : 0;
    if (!dpi) dpi = GetDpiForSystem();
    if (!dpi) dpi = 96;
    auto S = [dpi](int v) { return MulDiv(v, (int)dpi, 96); };

    NONCLIENTMETRICSW ncm = {};
    ncm.cbSize = sizeof(ncm);
    SystemParametersInfoForDpi(SPI_GETNONCLIENTMETRICS, sizeof(ncm), &ncm, 0, dpi);
    LOGFONTW lf = ncm.lfMessageFont;
    st.font = CreateFontIndirectW(&lf);
    lf.lfHeight = lf.lfHeight * 2;
    st.bigFont = CreateFontIndirectW(&lf);

    const DWORD style = WS_POPUP | WS_CAPTION | WS_SYSMENU;
    const DWORD exStyle = WS_EX_DLGMODALFRAME | WS_EX_TOPMOST;
    const wchar_t* title = req.isTime ? L"Select time" : L"Select date";
    HWND hwnd = CreateWindowExW(exStyle, kClass, title, style, 0, 0, 100, 100, req.owner, nullptr, g_module, nullptr);
    if (!hwnd && req.owner) { req.owner = nullptr; hwnd = CreateWindowExW(exStyle, kClass, title, style, 0, 0, 100, 100, nullptr, nullptr, g_module, nullptr); }

    if (!hwnd) {
        Push(req.id + "|error|CreateWindow failed");
    } else {
        SetWindowLongPtrW(hwnd, GWLP_USERDATA, (LONG_PTR)&st);

        const int pad = S(12), btnW = S(88), btnH = S(30), gap = S(8);
        int cw = 0, ch = 0;

        if (!req.isTime) {
            st.ctl = CreateWindowExW(0, MONTHCAL_CLASSW, L"", WS_CHILD | WS_VISIBLE | WS_TABSTOP,
                                     pad, pad, 10, 10, hwnd, (HMENU)(INT_PTR)101, g_module, nullptr);
            SendMessageW(st.ctl, WM_SETFONT, (WPARAM)st.font, TRUE);
            RECT r = {};
            MonthCal_GetMinReqRect(st.ctl, &r);
            cw = r.right - r.left;
            ch = r.bottom - r.top;
            SetWindowPos(st.ctl, nullptr, pad, pad, cw, ch, SWP_NOZORDER);

            SYSTEMTIME rng[2] = {};
            DWORD flags = 0;
            if (req.hasMin) { rng[0] = MakeST(req.minY, req.minM, req.minD, 0, 0); flags |= GDTR_MIN; }
            if (req.hasMax) { rng[1] = MakeST(req.maxY, req.maxM, req.maxD, 0, 0); flags |= GDTR_MAX; }
            if (flags) MonthCal_SetRange(st.ctl, flags, rng);
            SYSTEMTIME sel = MakeST(req.y, req.m, req.d, 0, 0);
            MonthCal_SetCurSel(st.ctl, &sel);
        } else {
            cw = S(220);
            ch = S(48);
            st.ctl = CreateWindowExW(0, DATETIMEPICK_CLASSW, L"",
                                     WS_CHILD | WS_VISIBLE | WS_TABSTOP | DTS_TIMEFORMAT | DTS_UPDOWN,
                                     pad, pad, cw, ch, hwnd, (HMENU)(INT_PTR)101, g_module, nullptr);
            SendMessageW(st.ctl, WM_SETFONT, (WPARAM)st.bigFont, TRUE);
            if (req.is24 == 1) DateTime_SetFormat(st.ctl, L"HH:mm");
            else if (req.is24 == 0) DateTime_SetFormat(st.ctl, L"hh:mm tt");
            if (req.hasMin) {
                SYSTEMTIME lo = MakeST(req.minY, req.minM, req.minD, req.minH, req.minMi);
                DateTime_SetRange(st.ctl, GDTR_MIN, &lo);
            }
            SYSTEMTIME t = MakeST(req.y, req.m, req.d, req.h, req.mi);
            DateTime_SetSystemtime(st.ctl, GDT_VALID, &t);
        }

        if (cw < btnW * 2 + gap) cw = btnW * 2 + gap;
        const int by = pad + ch + pad;
        HWND ok = CreateWindowExW(0, L"BUTTON", L"OK", WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON,
                                  pad + cw - btnW * 2 - gap, by, btnW, btnH, hwnd, (HMENU)(INT_PTR)IDOK, g_module, nullptr);
        HWND cancel = CreateWindowExW(0, L"BUTTON", L"Cancel", WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_PUSHBUTTON,
                                      pad + cw - btnW, by, btnW, btnH, hwnd, (HMENU)(INT_PTR)IDCANCEL, g_module, nullptr);
        SendMessageW(ok, WM_SETFONT, (WPARAM)st.font, TRUE);
        SendMessageW(cancel, WM_SETFONT, (WPARAM)st.font, TRUE);

        RECT rc = { 0, 0, pad * 2 + cw, by + btnH + pad };
        AdjustWindowRectExForDpi(&rc, style, FALSE, exStyle, dpi);
        const int ww = rc.right - rc.left, hh = rc.bottom - rc.top;

        HMONITOR mon = MonitorFromWindow(req.owner ? req.owner : GetDesktopWindow(), MONITOR_DEFAULTTOPRIMARY);
        MONITORINFO mi = {};
        mi.cbSize = sizeof(mi);
        GetMonitorInfoW(mon, &mi);
        RECT around = mi.rcWork;
        if (req.owner) {
            RECT o;
            if (GetWindowRect(req.owner, &o) && !IsIconic(req.owner)) around = o;
        }
        int x = around.left + ((around.right - around.left) - ww) / 2;
        int y = around.top + ((around.bottom - around.top) - hh) / 2;
        if (x + ww > mi.rcWork.right) x = mi.rcWork.right - ww;
        if (y + hh > mi.rcWork.bottom) y = mi.rcWork.bottom - hh;
        if (x < mi.rcWork.left) x = mi.rcWork.left;
        if (y < mi.rcWork.top) y = mi.rcWork.top;

        {
            std::lock_guard<std::mutex> lock(g_mutex);
            g_open = hwnd;
        }
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, ww, hh, SWP_SHOWWINDOW);
        SetForegroundWindow(hwnd);
        SetFocus(st.ctl);

        MSG msg;
        while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
            if (!IsDialogMessageW(hwnd, &msg)) {
                TranslateMessage(&msg);
                DispatchMessageW(&msg);
            }
        }
    }

    if (st.font) DeleteObject(st.font);
    if (st.bigFont) DeleteObject(st.bigFont);
    if (active) DeactivateActCtx(0, cookie);
    if (ctx != INVALID_HANDLE_VALUE) ReleaseActCtx(ctx);
}

HWND FindOwner() {
    HWND w = GetActiveWindow();
    if (w) return w;
    w = GetForegroundWindow();
    DWORD pid = 0;
    if (w) GetWindowThreadProcessId(w, &pid);
    return (w && pid == GetCurrentProcessId()) ? w : nullptr;
}

} // namespace

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        g_module = module;
        DisableThreadLibraryCalls(module);
    }
    return TRUE;
}

// csv: id|kind(0 date,1 time)|y|m|d|h|mi|is24|hasMin|y|m|d|hasMax|y|m|d
extern "C" __declspec(dllexport) void NDTP_Show(const char* csv) {
    std::vector<std::string> p = Split(csv ? csv : "", '|');
    if (p.size() < 16) { Push((p.empty() ? std::string("0") : p[0]) + "|error|bad arguments"); return; }

    Request r;
    r.id = p[0];
    r.isTime = atoi(p[1].c_str()) == 1;
    r.y = atoi(p[2].c_str()); r.m = atoi(p[3].c_str()); r.d = atoi(p[4].c_str());
    r.h = atoi(p[5].c_str()); r.mi = atoi(p[6].c_str());
    r.is24 = atoi(p[7].c_str());
    r.hasMin = atoi(p[8].c_str()) == 1;
    r.minY = atoi(p[9].c_str()); r.minM = atoi(p[10].c_str()); r.minD = atoi(p[11].c_str());
    r.hasMax = atoi(p[12].c_str()) == 1;
    r.maxY = atoi(p[13].c_str()); r.maxM = atoi(p[14].c_str()); r.maxD = atoi(p[15].c_str());
    if (p.size() >= 18) { r.minH = atoi(p[16].c_str()); r.minMi = atoi(p[17].c_str()); }
    r.owner = FindOwner();

    HWND previous = nullptr;
    {
        std::lock_guard<std::mutex> lock(g_mutex);
        previous = g_open;
    }
    if (previous) PostMessageW(previous, WM_CLOSE, 0, 0);   // answers the old request with "cancel"

    std::thread(DialogThread, r).detach();
}

// Copies the next finished result into buf (ASCII, NUL-terminated). Returns its length, 0 if none.
extern "C" __declspec(dllexport) int NDTP_Poll(unsigned char* buf, int cap) {
    std::lock_guard<std::mutex> lock(g_mutex);
    if (g_results.empty() || !buf || cap < 2) return 0;
    std::string s = g_results.front();
    g_results.pop_front();
    int n = (int)s.size();
    if (n > cap - 1) n = cap - 1;
    memcpy(buf, s.data(), (size_t)n);
    buf[n] = 0;
    return n;
}
