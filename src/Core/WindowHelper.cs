// This is fine here, there is no scenario where these should lead to a crash
// at least that's what I hope lmao
#pragma warning disable CS8618
namespace Horizon.Core;

/// <summary>
/// A common helper for Window operations
/// It allows for easy creation of new windows, modifing, accessing and closing them
/// </summary>
public static class WindowHelper
{
    public static WindowChrome MainWindow { get; private set; }
    public static nint HWND { get; private set; } = 0;

    static public void CreateMainWindow()
    {
        MainWindow = new()
        {
            Title = "Horizon",
            ExtendsContentIntoTitleBar = true
        };
        HWND = WindowNative.GetWindowHandle(MainWindow);
        //RestoreTabs();
        //RestoreWindowState();
        SetMinWindowSize();
        SetupBackdrop();
        //MainWindow.SetTitleBar(MainWindow.TitleBarControl);
        //MainWindow.AppWindow.Closing += AppWindow_Closing;
        ApplyWindowSettings();
    }

    /*private static void RestoreTabs()
    {
        RestoreSessionTabs.RestoreTabsOnStartup();
    }

    private static async void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        await RestoreSessionTabs.SaveTabsOnExit().WaitAsync(new System.Threading.CancellationToken());
        SaveWindowState();
    }*/

    private static OverlappedPresenter? _windowedPresenter;
    private static bool _wasMaximized;

    public static void SetFullScreen(bool fs)
    {
        if (fs != IsWindowInFullScreen())
        {
            if (fs)
            {
                // Keep the presenter instance, SetPresenter(Kind) would hand back a fresh one that lost the min size and maximized state
                _windowedPresenter = MainWindow.AppWindow.Presenter as OverlappedPresenter;
                _wasMaximized = _windowedPresenter?.State == OverlappedPresenterState.Maximized;
                MainWindow.AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
            }
            else if (_windowedPresenter != null)
            {
                MainWindow.AppWindow.SetPresenter(_windowedPresenter);
                if (_wasMaximized)
                {
                    _windowedPresenter.Maximize();
                }
            }
            else
            {
                MainWindow.AppWindow.SetPresenter(AppWindowPresenterKind.Default);
            }
        }

        MainWindow.SetFullScreenLayout(fs);
    }

    public static bool IsWindowInFullScreen()
    {
        if (MainWindow.AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen)
            return true;
        else
            return false;
    }

    static internal void SetupBackdrop()
    {
        switch (AppSettings.Current.Backdrop)
        {
            case BackdropKind.Acrylic:
                MainWindow.SystemBackdrop = new DesktopAcrylicBackdrop();
                break;
            case BackdropKind.MicaAlt:
                MainWindow.SystemBackdrop = new MicaBackdrop
                {
                    Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt
                };
                DwmHelper.ApplyMica(HWND, Windows.Win32.Graphics.Dwm.DWM_SYSTEMBACKDROP_TYPE.DWMSBT_TABBEDWINDOW);
                break;
            case BackdropKind.None:
                MainWindow.SystemBackdrop = null;
                break;
            default:
                MainWindow.SystemBackdrop = new MicaBackdrop();
                DwmHelper.ApplyMica(HWND, Windows.Win32.Graphics.Dwm.DWM_SYSTEMBACKDROP_TYPE.DWMSBT_MAINWINDOW);
                break;
        }
    }

    static private void ApplyWindowSettings()
    {
        if (AppSettings.Current.IsScreencaptureBlocked)
        {
            BlockScreencaptureForMainWindow(true);
        }
        AppSettings.Current.PropertyChanged += AppSettings_PropertyChanged;
    }

    // Settings that change how the window looks or behaves apply right away
    private static void AppSettings_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.Backdrop):
                SetupBackdrop();
                break;
            case nameof(AppSettings.IsScreencaptureBlocked):
                BlockScreencaptureForMainWindow(AppSettings.Current.IsScreencaptureBlocked);
                break;
        }
    }

    static public void ActivateMainWindow()
    {
        MainWindow.Activate();
    }

    /// <summary>
    /// Brings the main window back once one of its modal windows (settings, favorites manager) closed.
    /// Windows only reactivates the window itself, so the current tab is focused again for typing to reach the page
    /// </summary>
    static public void ReturnFromModalWindow()
    {
        MainWindow.Activate();
        // Queued so it runs once the modal window is gone and the main window takes input again
        _ = MainWindow.DispatcherQueue.TryEnqueue(MainWindow.FocusSelectedTab);
    }

    static public void RestoreMainWindow()
    {
        if (MainWindow == null)
            return;

        if (!MainWindow.DispatcherQueue.HasThreadAccess)
        {
            _ = MainWindow.DispatcherQueue.TryEnqueue(RestoreMainWindow);
            return;
        }

        Windows.Win32.Foundation.HWND hwnd = (Windows.Win32.Foundation.HWND)HWND;
        if (Windows.Win32.PInvoke.IsIconic(hwnd))
        {
            _ = Windows.Win32.PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_RESTORE);
        }
        Windows.Win32.PInvoke.SwitchToThisWindow(hwnd, true);
        MainWindow.Activate();
    }

    static public void CloseMainWindow()
    {
        MainWindow.Close();
    }

    static public void CreateNewTabInMainWindow(string title, string uri, Tab? requester = null, bool isInPrivate = false, TaskCompletionSource<CoreWebView2>? newWindowTarget = null)
    {
        int IndexOfRequester = -1;
        if (requester != null)
        {
            IndexOfRequester = MainViewModel.MainVM.Tabs.IndexOf(requester);
        }
        if (!MainWindow.DispatcherQueue.TryEnqueue(() =>
        {
            MainWindow.CreateTab(title, uri, isInPrivate, true, IndexOfRequester, newWindowTarget);
        }))
        {
            newWindowTarget?.TrySetCanceled();
        }
    }

    static public void CloseTabInMainWindow(Tab tab)
    {
        _ = MainWindow.DispatcherQueue.TryEnqueue(() =>
        {
            MainWindow.CloseTab(tab);
        });
    }

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(OverlappedPresenter))]
    static public void SetMinWindowSize()
    {
        if (MainWindow.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = 900;
            presenter.PreferredMinimumHeight = 500;
            presenter.Maximize();
        }
    }

    static public void BlockScreencaptureForMainWindow(bool b)
    {
        switch (b)
        {
            case true:
                Windows.Win32.PInvoke.SetWindowDisplayAffinity((Windows.Win32.Foundation.HWND)HWND, WINDOW_DISPLAY_AFFINITY.WDA_EXCLUDEFROMCAPTURE);
                break;
            case false:
                Windows.Win32.PInvoke.SetWindowDisplayAffinity((Windows.Win32.Foundation.HWND)HWND, WINDOW_DISPLAY_AFFINITY.WDA_NONE);
                break;
        }
    }

    static public void SetWindowOwner(nint OwnedHWND)
    {
#if Win64
        _ = Windows.Win32.PInvoke.SetWindowLongPtr((Windows.Win32.Foundation.HWND)OwnedHWND, WINDOW_LONG_PTR_INDEX.GWL_HWNDPARENT, HWND);
#else
        _ = Windows.Win32.PInvoke.SetWindowLong((Windows.Win32.Foundation.HWND)OwnedHWND, WINDOW_LONG_PTR_INDEX.GWL_HWNDPARENT, (int)HWND);
#endif
    }

    /*static public void SaveWindowState()
    {
        WindowState state = new()
        {
            X = MainWindow.AppWindow.Position.X,
            Y = MainWindow.AppWindow.Position.Y,
            Width = MainWindow.AppWindow.Size.Width,
            Height = MainWindow.AppWindow.Size.Height
        };
        bool IsMaximized = false;
        if (MainWindow.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            if (presenter.State == OverlappedPresenterState.Maximized)
            {
                IsMaximized = true;
            }
        }
        state.IsMaximized = IsMaximized;

        var json = JsonSerializer.Serialize(state, WindowStateSerializerContext.Default.WindowState);

        if (!string.IsNullOrEmpty(json))
        {
            SettingsHelper.SetSetting("WindowSettings", json);
        }
#if DEBUG
        System.Diagnostics.Debug.WriteLine(json);
#endif
    }*/

    /*private static void RestoreWindowState()
    {
        string WindowSettingsJson = SettingsHelper.GetSetting("WindowSettings");
        if (string.IsNullOrEmpty(WindowSettingsJson))
        {
            return;
        }

        WindowState? Settings = JsonSerializer.Deserialize(WindowSettingsJson, WindowStateSerializerContext.Default.WindowState);

        if (Settings == null)
        {
            return;
        }

        if (Settings.IsMaximized)
        {
            if (MainWindow.AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.Maximize();
            }
            return;
        }

        RectInt32 windowRect = new(
            Settings.X,
            Settings.Y,
            Settings.Width,
            Settings.Height
        );

        MainWindow.AppWindow.MoveAndResize(windowRect);
    }*/
}
