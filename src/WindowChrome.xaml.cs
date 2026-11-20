namespace Horizon;

/// <summary>
/// The main WindowChrome of the app. It displays the titlebar, the tab bar and the sidebar, as well as the the WebContent
/// </summary>
public sealed partial class WindowChrome : Window, INotifyPropertyChanged
{
    private readonly MainWindowViewModel MWVM = new();
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
#if DEBUG
        Logger.LogEvent(Logger.Severity.Info, "WindowChromeView", $"OnPropertyChanged, PropertyName: { propertyName}");
#endif
    }

    public WindowChrome()
    {
        InitializeComponent();
    }

    private void RootWindowGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateDragRegions();
    }

    private void BrowserControlIsland_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // The island is collapsed while in full screen, once it is laid out again the drag regions have to follow it
        UpdateDragRegions();
    }

    private void UpdateDragRegions()
    {
        if (AppWindowTitleBar.IsCustomizationSupported() && AppWindow.TitleBar.ExtendsContentIntoTitleBar)
        {
            if (MWVM._isFullScreenLayout)
            {
                // There is no title bar in full screen, a leftover rectangle would otherwise sit on top of the content
                this.AppWindow.TitleBar.SetDragRectangles([]);
                return;
            }

            if (BrowserControlIsland.ActualWidth == 0)
            {
                // Not laid out yet (e.g. right after leaving full screen), BrowserControlIsland_SizeChanged will get us here again
                return;
            }

            double scale = RootWindowGrid.XamlRoot.RasterizationScale;

            // Find where the BrowserControlIsland is rendered relative to the window container
            var transform = BrowserControlIsland.TransformToVisual(RootWindowGrid);
            var islandBounds = transform.TransformBounds(new Windows.Foundation.Rect(0, 0, BrowserControlIsland.ActualWidth, BrowserControlIsland.ActualHeight));

            var dragRects = new List<RectInt32>();

            int titleBarHeightPhysical = (int)(40 * scale);

            // From the left edge up to the exact start of the BrowserControlIsland
            // offset by 175 (in DIPs, like the rest of the layout) to accommodate for back/refresh/forward
            int navButtonsEndPhysical = (int)(175 * scale);
            int leftWidthPhysical = (int)(islandBounds.X * scale) - navButtonsEndPhysical;
            if (leftWidthPhysical > 0)
            {
                dragRects.Add(new RectInt32(navButtonsEndPhysical, 0, leftWidthPhysical, titleBarHeightPhysical));
            }

            // From the exact right edge of the BrowserControlIsland up to the system caption buttons
            int rightXPhysical = (int)((islandBounds.X + islandBounds.Width) * scale);
            int totalWidthPhysical = (int)(RootWindowGrid.ActualWidth * scale);

            int rightInsetPhysical = (int)this.AppWindow.TitleBar.RightInset;

            int rightWidthPhysical = totalWidthPhysical - rightXPhysical - rightInsetPhysical;
            if (rightWidthPhysical > 0)
            {
                dragRects.Add(new RectInt32(rightXPhysical, 0, rightWidthPhysical, titleBarHeightPhysical));
            }

            this.AppWindow.TitleBar.SetDragRectangles(dragRects.ToArray());
        }
    }

    

    /// <summary>
    /// Hides the window chrome (app icon, control island and tab sidebar) so the tab content can cover the whole screen,
    /// or brings the regular windowed layout back
    /// </summary>
    public void SetFullScreenLayout(bool fullScreen)
    {
        if (MWVM._isFullScreenLayout == fullScreen)
        {
            return;
        }
        MWVM._isFullScreenLayout = fullScreen;

        Visibility chromeVisibility = fullScreen ? Visibility.Collapsed : Visibility.Visible;
        AppIconHost.Visibility = chromeVisibility;
        BrowserControlIsland.Visibility = chromeVisibility;
        Sidebar.Visibility = chromeVisibility;

        if (fullScreen)
        {
            // The windowed margin pulls the content up into the title bar row, keep it so the exact XAML value comes back later
            MWVM._windowedTabContentHostMargin = TabContentHost.Margin;
            TabContentHost.Margin = new Thickness(0);
            Grid.SetColumnSpan(TabContentHost, 2);
        }
        else
        {
            TabContentHost.Margin = MWVM._windowedTabContentHostMargin;
            Grid.SetColumnSpan(TabContentHost, 1);
        }

        UpdateDragRegions();
    }

    public void CreateTab(string title, string launchurl, bool isinprivate = false, bool insertaftercurrent = false, int indexofrequester = -1, TaskCompletionSource<CoreWebView2>? newWindowTarget = null)
    {
        Tab tab = new()
        {
            IsInPrivate = isinprivate
        };
        TabCreationParams parameters = new()
        {
            LaunchUrl = launchurl,
            MyTab = tab,
            NewWindowTarget = newWindowTarget
        };

        WebContentHost NewWCI = new(parameters);

        tab.Title = title;
        tab.WebContentInstance = NewWCI;
        if (insertaftercurrent && indexofrequester != -1)
        {
            MainViewModel.MainVM.Tabs.Insert(indexofrequester + 1, tab);
            TabListView.SelectedItem = tab;
            return;
        }
        MainViewModel.MainVM.Tabs.Add(tab);
        TabListView.SelectedItem = tab;
    }

    private void TabListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ListView listView = (ListView)sender;
        Tab? item = (Tab?)listView.SelectedItem;
        if (item != null)
        {
            SelectedTab = item;
            TabContentHost.Content = item.WebContentInstance;

            // Switching tabs hands the keyboard to the new tab like in other browsers, so typing reaches the page right away.
            // Not while the user is arrowing through the tab list though, that would pull them out of it after every step
            bool isArrowingThroughTabs = listView.XamlRoot is XamlRoot xamlRoot
                && FocusManager.GetFocusedElement(xamlRoot) is ListViewItem { FocusState: FocusState.Keyboard } focusedTab
                && listView.IndexFromContainer(focusedTab) != -1;
            if (!isArrowingThroughTabs)
            {
                item.WebContentInstance?.FocusContent();
            }
        }
    }

    /// <summary>
    /// Gives keyboard focus back to the current tab, e.g. once a window that was opened on top of this one closed
    /// </summary>
    public void FocusSelectedTab()
    {
        SelectedTab?.WebContentInstance?.FocusContent();
    }

    private void CloseTabButton_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var tab = (Tab)button.DataContext;
        CloseTab(tab);
    }

    public void CloseTab(Tab tab)
    {
        // The tab may already be gone, e.g. the user closed it while the page was asking to close itself
        if (!MainViewModel.MainVM.Tabs.Contains(tab))
        {
            return;
        }

        if (MainViewModel.MainVM.Tabs.Count > 1)
        {
            RecentTabs.AddTab(tab);
            int index = MainViewModel.MainVM.Tabs.IndexOf(tab);
            tab.WebContentInstance?.Dispose();
            tab.WebContentInstance = null;
            if (index == 0)
            {
                TabListView.SelectedIndex = 1;
            }
            else
            {
                TabListView.SelectedIndex = index - 1;
            }
            MainViewModel.MainVM.Tabs.Remove(tab);
        }
        else
        {
            WindowHelper.CloseMainWindow();
        }
    }

    /// <summary>
    /// Closes multiple tabs at once while keeping <paramref name="tabToKeep"/> open and selected
    /// </summary>
    private void CloseTabs(IEnumerable<Tab> tabs, Tab tabToKeep)
    {
        TabListView.SelectedItem = tabToKeep; // Select the surviving tab first so the content host never points at a disposed instance
        foreach (Tab tab in tabs.Where(t => t != tabToKeep).ToList())
        {
            RecentTabs.AddTab(tab);
            tab.WebContentInstance?.Dispose();
            tab.WebContentInstance = null;
            MainViewModel.MainVM.Tabs.Remove(tab);
        }
    }


    private Tab? _selectedTab;

    public Tab? SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (_selectedTab != value)
            {
                _selectedTab = value;
                OnPropertyChanged();
            }
        }
    }

    private void ToolbarButton_Click(object sender, RoutedEventArgs e)
    {
        switch (((Button)sender).Tag)
        {
            case "CopyLink":
                string? currentUrl = SelectedTab?.WebContentInstance?.CurrentUrl;
                if (!string.IsNullOrEmpty(currentUrl))
                {
                    ClipboardHelper.CopyTextToClipboard(currentUrl);
                }
                /*DevWinUI.Growl.Success(new DevWinUI.GrowlInfo
                {
                    ShowDateTime = false,
                    Title = "Success",
                    Message = "Copied link!"
                });*/
                break;
            case "NewTab":
                CreateTab("New tab", string.Empty);
                break;
            case "NewPrivateTab":
                CreateTab("New InPrivate tab", string.Empty, true);
                break;
            case "FavoritesManager":
                _ = new Views.FavoritesManagerWindow();
                break;
        }
    }

    private void ToolbarFlyoutItem_Click(object sender, RoutedEventArgs e)
    {
        switch (((MenuFlyoutItem)sender).Tag)
        {
            case "RecentlyClosed":
                System.Diagnostics.Debug.WriteLine(RecentTabs.RecentTabsList.ToString());
                break;
            case "Downloads":
                CreateTab("Downloads", "edge://downloads");
                break;
            case "History":
                CreateTab("History", "edge://history");
                break;
            case "Crashes":
                CreateTab("Crashes", "edge://crashes");
                break;
            case "Flags":
                CreateTab("Flags", "edge://flags");
                break;
            case "GPU":
                CreateTab("GPU Internals", "edge://gpu");
                break;
            case "Inspect":
                CreateTab("Inspect", "edge://inspect");
                break;
            case "Modules":
                CreateTab("Inspect", "edge://modules");
                break;
            case "WhatsNew":
                CreateTab("Release notes", "https://github.com/horizon-developers/browser/releases/latest");
                break;
            case "Settings":
                _ = new Views.SettingsWindow();
                break;
            default:
                SelectedTab?.WebContentInstance?.ForwardedEvent((string)((MenuFlyoutItem)sender).Tag);
                break;
        }
    }

    private void TabItem_MouseEvent(object sender, PointerRoutedEventArgs e)
    {
        //System.Diagnostics.Debug.WriteLine(sender.GetType().Name);
        var pointer = e.GetCurrentPoint(sender as Grid);
        if (pointer.Properties.IsMiddleButtonPressed)
        {
            var button = (Grid)sender;
            var tab = (Tab)button.DataContext;
            CloseTab(tab);
        }
    }

    Tab? CTXSelectedTab;
    private void TabListView_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        CTXSelectedTab = ((FrameworkElement)e.OriginalSource).DataContext as Tab;
    }

    private void TabCTXItem_Click(object sender, RoutedEventArgs e)
    {
        if (CTXSelectedTab == null)
        {
            return;
        }

        var ThisWCI = CTXSelectedTab.WebContentInstance;

        if (ThisWCI == null)
        {
            return;
        }

        switch (((MenuFlyoutItem)sender).Tag)
        {
            case "Duplicate":
                string URL = ThisWCI.CurrentUrl ?? string.Empty;
                // A duplicate of an InPrivate tab has to stay InPrivate, or the page ends up in regular history and cookies
                CreateTab(CTXSelectedTab.IsInPrivate ? "New InPrivate tab" : "New tab", URL, CTXSelectedTab.IsInPrivate);
                break;
            case "CloseBelow":
                int belowIndex = MainViewModel.MainVM.Tabs.IndexOf(CTXSelectedTab);
                CloseTabs(MainViewModel.MainVM.Tabs.Skip(belowIndex + 1), CTXSelectedTab);
                break;
            case "CloseAbove":
                int aboveIndex = MainViewModel.MainVM.Tabs.IndexOf(CTXSelectedTab);
                CloseTabs(MainViewModel.MainVM.Tabs.Take(aboveIndex), CTXSelectedTab);
                break;
            case "CloseOthers":
                CloseTabs(MainViewModel.MainVM.Tabs, CTXSelectedTab);
                break;
        }
    }

    #region Favorites flyout
    private void FavoritesFlyoutButton_Click(object sender, RoutedEventArgs e)
    {
        FavoritesFlyout.ShowAt(FavoritesBtn);
        FavoritesListView.SelectedItem = null;
    }

    private void FavoritesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItem != null)
        {
            FavoriteItem item = (FavoriteItem)listView.SelectedItem;
            CreateTab(item.Title, item.Url);
            FavoritesFlyout.Hide();
        }
    }

    FavoriteItem? FavSelectedItem;
    private void FavoritesListView_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        FavSelectedItem = ((FrameworkElement)e.OriginalSource).DataContext as FavoriteItem;
    }

    private void FavContextItem_Click(object sender, RoutedEventArgs e)
    {
        if (FavSelectedItem == null)
        {
            return;
        }
        switch (((AppBarButton)sender).Tag)
        {
            case "Copy":
                ClipboardHelper.CopyTextToClipboard(FavSelectedItem.Url);
                break;
            case "Delete":
                FavoritesListView.SelectedItem = null;
                FavoritesHelper.RemoveFavorite(FavSelectedItem);
                break;
            case "CopyText":
                ClipboardHelper.CopyTextToClipboard(FavSelectedItem.Title);
                break;
        }
        FavoritesContextMenu.Hide();
    }
    #endregion

    private void UrlBoxButton_Click(object sender, RoutedEventArgs e)
    {
        SelectedTab?.WebContentInstance?.ToggleUrlBox();
    }
}
