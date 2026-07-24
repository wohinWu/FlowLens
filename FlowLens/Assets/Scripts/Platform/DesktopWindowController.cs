// ============================================================
// DesktopWindowController.cs
// 通过 Win32 API 把游戏窗口在「全屏/常规窗口(full)」与
// 「桌面右下角无边框置顶小窗(overlay)」之间切换，用于望远镜悬浮窗。
//
// 仅在 Windows Standalone 运行时生效；编辑器内为 no-op（避免误操作编辑器窗口），
// 由 TelescopeController 负责在编辑器内降级为角落面板。
//
// Player Settings 建议：Resizable Window 开启、非全屏、Run In Background 开启。
// 透明穿透为高风险可选项，默认不开启（校验清单第 10 条）。
// ============================================================

using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
#endif

namespace FlowLens.Platform
{
    public class DesktopWindowController : MonoBehaviour
    {
        public static DesktopWindowController Instance { get; private set; }

        [Header("Overlay (右下角小窗) 尺寸")]
        [SerializeField] private int _overlayWidth = 440;
        [SerializeField] private int _overlayHeight = 340;
        [SerializeField] private int _overlayMargin = 24;

        [Header("Full (常规窗口) 尺寸")]
        [SerializeField] private int _fullWidth = 1280;
        [SerializeField] private int _fullHeight = 720;

        public bool IsOverlay { get; private set; }

        /// <summary>编辑器内为 true，调用方据此降级为画布角落面板。</summary>
        public bool IsNoOp
        {
            get
            {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                return false;
#else
                return true;
#endif
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const int GWL_STYLE = -16;
        private const uint WS_POPUP = 0x80000000;
        private const uint WS_VISIBLE = 0x10000000;
        private const uint WS_OVERLAPPEDWINDOW = 0x00CF0000;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const int SPI_GETWORKAREA = 0x0030;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll", SetLastError = true)] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] private static extern bool SystemParametersInfo(int uAction, int uParam, ref RECT lpvParam, int fuWinIni);

        private IntPtr _hwnd = IntPtr.Zero;

        private IntPtr GetHwnd()
        {
            if (_hwnd == IntPtr.Zero) _hwnd = GetActiveWindow();
            return _hwnd;
        }
#endif

        public void EnterOverlayMode()
        {
            IsOverlay = true;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                IntPtr hwnd = GetHwnd();
                if (hwnd == IntPtr.Zero) return;

                SetWindowLong(hwnd, GWL_STYLE, WS_POPUP | WS_VISIBLE);

                RECT work = new RECT();
                int sw = Screen.currentResolution.width;
                int sh = Screen.currentResolution.height;
                if (SystemParametersInfo(SPI_GETWORKAREA, 0, ref work, 0))
                {
                    sw = work.right; sh = work.bottom;
                }

                int x = sw - _overlayWidth - _overlayMargin;
                int y = sh - _overlayHeight - _overlayMargin;
                SetWindowPos(hwnd, HWND_TOPMOST, x, y, _overlayWidth, _overlayHeight, SWP_SHOWWINDOW | SWP_FRAMECHANGED);
            }
            catch (Exception ex) { Debug.LogWarning("[DesktopWindowController] overlay failed: " + ex.Message); }
#endif
        }

        public void EnterFullMode()
        {
            IsOverlay = false;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                IntPtr hwnd = GetHwnd();
                if (hwnd == IntPtr.Zero) return;

                SetWindowLong(hwnd, GWL_STYLE, WS_OVERLAPPEDWINDOW | WS_VISIBLE);

                int sw = Screen.currentResolution.width;
                int sh = Screen.currentResolution.height;
                int x = Mathf.Max(0, (sw - _fullWidth) / 2);
                int y = Mathf.Max(0, (sh - _fullHeight) / 2);
                SetWindowPos(hwnd, HWND_NOTOPMOST, x, y, _fullWidth, _fullHeight, SWP_SHOWWINDOW | SWP_FRAMECHANGED);
            }
            catch (Exception ex) { Debug.LogWarning("[DesktopWindowController] full failed: " + ex.Message); }
#endif
        }
    }
}
