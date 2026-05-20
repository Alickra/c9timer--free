using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using C9Timer.Models;

namespace C9Timer.Views;

public sealed partial class ForumPage : Page
{
    private int _currentPage = 1;
    private int _totalPages = 1;

    public ForumPage()
    {
        this.InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        if (!App.AuthService.IsLoggedIn)
        {
            NotLoggedInPanel.Visibility = Visibility.Visible;
            return;
        }
        NotLoggedInPanel.Visibility = Visibility.Collapsed;

        try
        {
            var regions = await App.ForumService.GetRegionsAsync();
            RegionComboBox.Items.Clear();
            RegionComboBox.Items.Add(new ComboBoxItem { Content = "全部", Tag = "" });
            foreach (var r in regions)
            {
                RegionComboBox.Items.Add(new ComboBoxItem { Content = r.Name, Tag = r.Name });
            }
            RegionComboBox.SelectedIndex = 0;
        }
        catch { }

        await LoadPostsAsync();
    }

    private async void Filter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _currentPage = 1;
        await LoadPostsAsync();
    }

    private async Task LoadPostsAsync()
    {
        if (!App.AuthService.IsLoggedIn) return;
        if (LoadingRing == null) return;

        LoadingRing.IsActive = true;
        LoadingRing.Visibility = Visibility.Visible;

        try
        {
            var type = (TypeComboBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString();
            var region = (RegionComboBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString();
            if (string.IsNullOrEmpty(type)) type = null;
            if (string.IsNullOrEmpty(region)) region = null;

            var result = await App.ForumService.GetPostsAsync(type, region, null, _currentPage);
            PostsList.ItemsSource = result.Items;
            _totalPages = Math.Max(1, (int)Math.Ceiling(result.Total / (double)result.PageSize));
            UpdatePagination();
        }
        catch { }
        finally
        {
            LoadingRing.IsActive = false;
            LoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdatePagination()
    {
        PageInfoText.Text = $"{_currentPage} / {_totalPages}";
        PrevPageButton.IsEnabled = _currentPage > 1;
        NextPageButton.IsEnabled = _currentPage < _totalPages;
    }

    private async void PrevPage_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage > 1)
        {
            _currentPage--;
            await LoadPostsAsync();
        }
    }

    private async void NextPage_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage < _totalPages)
        {
            _currentPage++;
            await LoadPostsAsync();
        }
    }

    private void PostsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ForumPost post)
        {
            ShowPostDetail(post.Id);
        }
    }

    private async void ShowPostDetail(string postId)
    {
        var detail = await App.ForumService.GetPostDetailAsync(postId);
        if (detail == null) return;

        var dialog = new ContentDialog
        {
            Title = detail.Title,
            CloseButtonText = "关闭",
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme,
        };

        var panel = new StackPanel { Spacing = 12, MaxWidth = 500 };

        var typeAndRegion = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        typeAndRegion.Children.Add(new TextBlock
        {
            Text = detail.Type == "buy" ? "收购" : "出售",
            FontSize = 12,
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Microsoft.UI.Colors.White),
            Padding = new Thickness(6, 2, 6, 2),
        });
        if (!string.IsNullOrEmpty(detail.Price))
        {
            typeAndRegion.Children.Add(new TextBlock
            {
                Text = detail.Price,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        typeAndRegion.Children.Add(new TextBlock
        {
            Text = detail.ServerRegion,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(typeAndRegion);

        panel.Children.Add(new TextBlock
        {
            Text = detail.Content,
            TextWrapping = TextWrapping.Wrap,
        });

        if (detail.Replies.Count > 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = $"回复 ({detail.Replies.Count})",
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 0),
            });

            foreach (var reply in detail.Replies)
            {
                var replyPanel = new StackPanel { Spacing = 4, Margin = new Thickness(0, 4, 0, 4) };
                replyPanel.Children.Add(new TextBlock
                {
                    Text = reply.AuthorName,
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                });
                replyPanel.Children.Add(new TextBlock
                {
                    Text = reply.Content,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 13,
                });
                panel.Children.Add(replyPanel);
            }
        }

        dialog.Content = new ScrollViewer { Content = panel, MaxHeight = 400 };
        await dialog.ShowAsync();
    }

    private async void CreatePost_Click(object sender, RoutedEventArgs e)
    {
        if (!App.AuthService.IsLoggedIn) return;

        var dialog = new ContentDialog
        {
            Title = "发帖",
            PrimaryButtonText = "发布",
            CloseButtonText = "取消",
            XamlRoot = this.XamlRoot,
            RequestedTheme = App.CurrentTheme,
        };

        var panel = new StackPanel { Spacing = 12, MinWidth = 400 };

        var titleBox = new TextBox { Header = "标题", PlaceholderText = "输入标题" };
        var contentBox = new TextBox
        {
            Header = "内容",
            PlaceholderText = "输入内容",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Height = 120,
        };
        var typeBox = new ComboBox { Header = "类型", HorizontalAlignment = HorizontalAlignment.Stretch };
        typeBox.Items.Add(new ComboBoxItem { Content = "出售", Tag = "sell" });
        typeBox.Items.Add(new ComboBoxItem { Content = "收购", Tag = "buy" });
        typeBox.SelectedIndex = 0;

        var priceBox = new TextBox { Header = "价格", PlaceholderText = "可选" };

        panel.Children.Add(titleBox);
        panel.Children.Add(contentBox);
        panel.Children.Add(typeBox);
        panel.Children.Add(priceBox);

        dialog.Content = panel;

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            var title = titleBox.Text.Trim();
            var content = contentBox.Text.Trim();
            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(content)) return;

            var type = (typeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "sell";
            var price = priceBox.Text.Trim();

            var request = new CreatePostRequest
            {
                Title = title,
                Content = content,
                Type = type,
                Price = string.IsNullOrEmpty(price) ? null : price,
            };

            var (success, error, _) = await App.ForumService.CreatePostAsync(request);
            if (success)
            {
                _currentPage = 1;
                await LoadPostsAsync();
            }
        }
    }
}
