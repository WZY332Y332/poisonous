// Copyright (c) Richasy. All rights reserved.

using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Bili.DI.Container;
using Bili.Models.App.Constants;
using Bili.Models.App.Other;
using Bili.Models.Enums;
using Bili.Toolkit.Interfaces;
using Bili.ViewModels.Interfaces;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Markup;

namespace Bili.App.Controls.Player
{
    /// <summary>
    /// 播放页面面板.
    /// </summary>
    [ContentProperty(Name = "Player")]
    public sealed class PlayerPagePanel : ReactiveControl<IPlayerPageViewModel>
    {
        /// <summary>
        /// <see cref="Player"/> 的依赖属性.
        /// </summary>
        public static readonly DependencyProperty PlayerProperty =
            DependencyProperty.Register(nameof(Player), typeof(object), typeof(PlayerPagePanel), new PropertyMetadata(default));

        /// <summary>
        /// <see cref="Dashboard"/> 的依赖属性.
        /// </summary>
        public static readonly DependencyProperty DashboardProperty =
            DependencyProperty.Register(nameof(Dashboard), typeof(object), typeof(PlayerPagePanel), new PropertyMetadata(default));

        /// <summary>
        /// <see cref="SectionHeaderItemsSource"/> 的依赖属性.
        /// </summary>
        public static readonly DependencyProperty SectionHeaderItemsSourceProperty =
            DependencyProperty.Register(nameof(SectionHeaderItemsSource), typeof(object), typeof(PlayerPagePanel), new PropertyMetadata(default));

        /// <summary>
        /// <see cref="SectionContent"/> 的依赖属性.
        /// </summary>
        public static readonly DependencyProperty SectionContentProperty =
            DependencyProperty.Register(nameof(SectionContent), typeof(object), typeof(PlayerPagePanel), new PropertyMetadata(default));

        /// <summary>
        /// <see cref="SectionHeaderSelectedItem"/> 的依赖属性.
        /// </summary>
        public static readonly DependencyProperty SectionHeaderSelectedItemProperty =
            DependencyProperty.Register(nameof(SectionHeaderSelectedItem), typeof(object), typeof(PlayerPagePanel), new PropertyMetadata(default));

        /// <summary>
        /// <see cref="Descriptor"/> 的依赖属性.
        /// </summary>
        public static readonly DependencyProperty DescriptorProperty =
            DependencyProperty.Register(nameof(Descriptor), typeof(object), typeof(PlayerPagePanel), new PropertyMetadata(default, new PropertyChangedCallback(OnDescriptorChanged)));

        private readonly double _mediumWindowWidth;
        private SplitView _splitView;
        private FrameworkElement _playerComponent;
        private FrameworkElement _rootGrid;
        private ContentPresenter _headerHost;
        private ContentPresenter _footerHost;
        private ISettingsToolkit _settingsToolkit;
        private ButtonBase _expandButton;
        private bool _logNextSizeChange;

        /// <summary>
        /// Initializes a new instance of the <see cref="PlayerPagePanel"/> class.
        /// </summary>
        public PlayerPagePanel()
        {
            DefaultStyleKey = typeof(PlayerPagePanel);
            _mediumWindowWidth = Locator.Instance.GetService<IResourceToolkit>().GetResource<double>(AppConstants.MediumWindowThresholdWidthKey);
            _settingsToolkit = Locator.Instance.GetService<ISettingsToolkit>();
            SizeChanged += OnSizeChanged;
            Loaded += OnLoadedAsync;
            Unloaded += OnUnloaded;
        }

        private static void OnDescriptorChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
            => (sender as PlayerPagePanel)?.ApplyLayoutStyle();

        /// <summary>
        /// 区块标头被点击.
        /// </summary>
        public event EventHandler<PlayerSectionHeader> SectionHeaderItemInvoked;

        /// <summary>
        /// 播放器组件.
        /// </summary>
        public object Player
        {
            get { return (object)GetValue(PlayerProperty); }
            set { SetValue(PlayerProperty, value); }
        }

        /// <summary>
        /// 信息面板组件.
        /// </summary>
        public object Dashboard
        {
            get { return (object)GetValue(DashboardProperty); }
            set { SetValue(DashboardProperty, value); }
        }

        /// <summary>
        /// 描述组件.
        /// </summary>
        public object Descriptor
        {
            get { return (object)GetValue(DescriptorProperty); }
            set { SetValue(DescriptorProperty, value); }
        }

        /// <summary>
        /// 侧面板的头部数据源.
        /// </summary>
        public object SectionHeaderItemsSource
        {
            get { return (object)GetValue(SectionHeaderItemsSourceProperty); }
            set { SetValue(SectionHeaderItemsSourceProperty, value); }
        }

        /// <summary>
        /// 侧面板头部选中条目.
        /// </summary>
        public object SectionHeaderSelectedItem
        {
            get { return (object)GetValue(SectionHeaderSelectedItemProperty); }
            set { SetValue(SectionHeaderSelectedItemProperty, value); }
        }

        /// <summary>
        /// 侧面板的内容.
        /// </summary>
        public object SectionContent
        {
            get { return (object)GetValue(SectionContentProperty); }
            set { SetValue(SectionContentProperty, value); }
        }

        internal override void OnViewModelChanged(DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is IPlayerPageViewModel oldVM)
            {
                oldVM.MediaPlayerViewModel.PropertyChanged -= OnViewModelPropertyChangedAsync;
                oldVM.MediaPlayerViewModel.MediaPlayerChanged -= OnMediaPlayerChangedAsync;
            }

            if (e.NewValue is IPlayerPageViewModel vm)
            {
                vm.MediaPlayerViewModel.PropertyChanged -= OnViewModelPropertyChangedAsync;
                vm.MediaPlayerViewModel.PropertyChanged += OnViewModelPropertyChangedAsync;
                vm.MediaPlayerViewModel.MediaPlayerChanged += OnMediaPlayerChangedAsync;
            }
        }

        /// <inheritdoc/>
        protected override void OnApplyTemplate()
        {
            _splitView = GetTemplateChild("RootView") as SplitView;
            _playerComponent = GetTemplateChild("PlayerComponent") as FrameworkElement;
            _rootGrid = GetTemplateChild("RootGrid") as FrameworkElement;
            _headerHost = GetTemplateChild("HeaderHost") as ContentPresenter;
            _footerHost = GetTemplateChild("FooterHost") as ContentPresenter;

            ApplyLayoutStyle();
            _expandButton = GetTemplateChild("ExpandButton") as ButtonBase;
            var sectionView = GetTemplateChild("SectionNavigationView") as Microsoft.UI.Xaml.Controls.NavigationView;

            _expandButton.Click += OnExpandButtonClick;
            sectionView.ItemInvoked += OnSectionViewItemInvoked;
        }

        private async void OnViewModelPropertyChangedAsync(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ViewModel.MediaPlayerViewModel.DisplayMode))
            {
                await ChangeVisualStateFromDisplayModeAsync();
            }
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            var displayMode = ViewModel?.MediaPlayerViewModel?.DisplayMode ?? Models.Enums.PlayerDisplayMode.Default;
            if (displayMode != Models.Enums.PlayerDisplayMode.Default || _logNextSizeChange)
            {
                AppLogger.Info(
                    "PlayerLayout",
                    $"Panel size changed: previous={e.PreviousSize.Width:0.##}x{e.PreviousSize.Height:0.##}, new={e.NewSize.Width:0.##}x{e.NewSize.Height:0.##}. {GetDisplayDiagnostics(ApplicationView.GetForCurrentView())}");
                _logNextSizeChange = false;
            }

            if (displayMode != Models.Enums.PlayerDisplayMode.Default)
            {
                return;
            }

            var width = Window.Current.Bounds.Width;
            if (width >= _mediumWindowWidth)
            {
                VisualStateManager.GoToState(this, "NormalState", false);
            }
            else
            {
                VisualStateManager.GoToState(this, "NarrowState", false);
            }
        }

        private void ApplyLayoutStyle()
        {
            if (_headerHost == null || _footerHost == null)
            {
                return;
            }

            if (Descriptor == null)
            {
                return;
            }

            var isOfficial = _settingsToolkit == null
                || _settingsToolkit.ReadLocalSetting(SettingNames.PlayerPageOfficialLayout, true);

            // Descriptor 只能挂在一个宿主上，先清空再赋值
            _headerHost.Content = null;
            _footerHost.Content = null;

            if (isOfficial)
            {
                // 官方风格：标题、作者、播放数据在视频上方
                _headerHost.Content = Descriptor;
                _headerHost.Visibility = Visibility.Visible;
                _footerHost.Visibility = Visibility.Collapsed;
            }
            else
            {
                // 经典风格：信息放在视频下方
                _footerHost.Content = Descriptor;
                _footerHost.Visibility = Visibility.Visible;
                _headerHost.Visibility = Visibility.Collapsed;
            }
        }
        private void UpdatePlayerSize()
        {
            if (_playerComponent == null)
            {
                return;
            }

            var displayMode = ViewModel?.MediaPlayerViewModel?.DisplayMode ?? Models.Enums.PlayerDisplayMode.Default;
            if (displayMode != Models.Enums.PlayerDisplayMode.Default)
            {
                // 全屏/全窗口模式下直接铺满
                var windowHeight = Window.Current.Bounds.Height;
                AppLogger.Info(
                    "PlayerLayout",
                    $"Sizing player for expanded mode: mode={displayMode}, windowHeight={windowHeight:0.##}, currentHeight={_playerComponent.Height:0.##}. {GetDisplayDiagnostics(ApplicationView.GetForCurrentView())}");
                _playerComponent.Height = windowHeight;
                return;
            }

            // 常规模式：按 16:9 计算播放区高度，页面内容超出时可滚动
            var width = _rootGrid?.ActualWidth ?? ActualWidth;
            if (width <= 0)
            {
                return;
            }

            var targetHeight = Math.Max(240d, width * 9d / 16d);
            if (Math.Abs(_playerComponent.Height - targetHeight) > 1)
            {
                AppLogger.Info(
                    "PlayerLayout",
                    $"Sizing player for standard mode: rootWidth={width:0.##}, targetHeight={targetHeight:0.##}, currentHeight={_playerComponent.Height:0.##}. {GetDisplayDiagnostics(ApplicationView.GetForCurrentView())}");
                _playerComponent.Height = targetHeight;
            }
        }
        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel?.MediaPlayerViewModel != null)
            {
                ViewModel.MediaPlayerViewModel.PropertyChanged -= OnViewModelPropertyChangedAsync;
                ViewModel.MediaPlayerViewModel.MediaPlayerChanged -= OnMediaPlayerChangedAsync;
            }
        }

        private async void OnLoadedAsync(object sender, RoutedEventArgs e)
        {
            await ChangeVisualStateFromDisplayModeAsync();
            UpdatePlayerSize();
            ApplyLayoutStyle();
        }

        private async void OnMediaPlayerChangedAsync(object sender, object e)
            => await ChangeVisualStateFromDisplayModeAsync();

        private async Task ChangeVisualStateFromDisplayModeAsync()
        {
            var mediaVM = ViewModel?.MediaPlayerViewModel;
            if (mediaVM == null)
            {
                return;
            }

            var appView = ApplicationView.GetForCurrentView();
            _logNextSizeChange = true;
            AppLogger.Info(
                "PlayerLayout",
                $"Applying display mode: requested={mediaVM.DisplayMode}, {GetDisplayDiagnostics(appView)}");

            if (mediaVM.DisplayMode == Models.Enums.PlayerDisplayMode.Default)
            {
                ToggleFullPlayerState(false);
                if (appView.IsFullScreenMode)
                {
                    appView.ExitFullScreenMode();
                }
                else if (appView.ViewMode != ApplicationViewMode.Default)
                {
                    await appView.TryEnterViewModeAsync(ApplicationViewMode.Default).AsTask();
                }

                AppLogger.Info("PlayerLayout", $"Applied default display mode. {GetDisplayDiagnostics(appView)}");
            }
            else if (mediaVM.DisplayMode == Models.Enums.PlayerDisplayMode.FullWindow)
            {
                ToggleFullPlayerState(true);
                if (appView.IsFullScreenMode)
                {
                    appView.ExitFullScreenMode();
                }
            }
            else if (mediaVM.DisplayMode == Models.Enums.PlayerDisplayMode.FullScreen)
            {
                ToggleFullPlayerState(true);
                if (!appView.IsFullScreenMode)
                {
                    var entered = appView.TryEnterFullScreenMode();
                    var message = $"TryEnterFullScreenMode returned={entered}. {GetDisplayDiagnostics(appView)}";
                    if (entered)
                    {
                        AppLogger.Info("PlayerLayout", message);
                    }
                    else
                    {
                        AppLogger.Warn("PlayerLayout", message);
                    }
                }
                else
                {
                    AppLogger.Info("PlayerLayout", $"Already in system full-screen mode. {GetDisplayDiagnostics(appView)}");
                }
            }
            else if (mediaVM.DisplayMode == Models.Enums.PlayerDisplayMode.CompactOverlay)
            {
                ToggleFullPlayerState(true);
                if (appView.ViewMode != ApplicationViewMode.CompactOverlay)
                {
                    await appView.TryEnterViewModeAsync(ApplicationViewMode.CompactOverlay).AsTask();
                }
            }
        }

        private string GetDisplayDiagnostics(ApplicationView appView)
        {
            var windowBounds = Window.Current.Bounds;
            var visibleBounds = appView.VisibleBounds;
            return $"displayMode={ViewModel?.MediaPlayerViewModel?.DisplayMode}, systemFullScreen={appView.IsFullScreenMode}, viewMode={appView.ViewMode}, "
                + $"windowBounds={windowBounds.Width:0.##}x{windowBounds.Height:0.##}, "
                + $"visibleBounds={visibleBounds.X:0.##},{visibleBounds.Y:0.##} {visibleBounds.Width:0.##}x{visibleBounds.Height:0.##}, "
                + $"panel={ActualWidth:0.##}x{ActualHeight:0.##}, "
                + $"root={(_rootGrid?.ActualWidth ?? 0):0.##}x{(_rootGrid?.ActualHeight ?? 0):0.##}, "
                + $"player={(_playerComponent?.ActualWidth ?? 0):0.##}x{(_playerComponent?.ActualHeight ?? 0):0.##}, "
                + $"playerHeightProperty={(_playerComponent?.Height ?? 0):0.##}";
        }

        /// <summary>
        /// 切换全视窗播放器状态.
        /// </summary>
        /// <param name="isFullPlayer">是否将播放器扩展到全视窗.</param>
        private void ToggleFullPlayerState(bool isFullPlayer)
        {
            if (isFullPlayer)
            {
                VisualStateManager.GoToState(this, "FullPlayerState", false);
            }
            else
            {
                VisualStateManager.GoToState(this, "StandardState", false);
            }

            UpdatePlayerSize();
        }

        private void OnExpandButtonClick(object sender, RoutedEventArgs e)
        {
            _splitView.IsPaneOpen = true;
            if (_expandButton is ToggleButton btn)
            {
                btn.IsChecked = false;
            }
        }

        private void OnSectionViewItemInvoked(Microsoft.UI.Xaml.Controls.NavigationView sender, Microsoft.UI.Xaml.Controls.NavigationViewItemInvokedEventArgs args)
        {
            var item = args.InvokedItem as PlayerSectionHeader;
            SectionHeaderItemInvoked?.Invoke(this, item);
        }
    }
}
