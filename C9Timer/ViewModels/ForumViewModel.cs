using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using C9Timer.Models;
using C9Timer.Services;

namespace C9Timer.ViewModels;

public partial class ForumViewModel : ViewModelBase
{
    private readonly ForumService _forumService;

    [ObservableProperty]
    private ObservableCollection<ForumPost> _posts = new();

    [ObservableProperty]
    private string? _filterType;

    [ObservableProperty]
    private string? _filterRegion;

    [ObservableProperty]
    private string? _filterTag;

    [ObservableProperty]
    private int _currentPage = 1;

    [ObservableProperty]
    private int _totalPages = 1;

    [ObservableProperty]
    private ObservableCollection<ServerRegion> _regions = new();

    [ObservableProperty]
    private ObservableCollection<ForumTag> _tags = new();

    [ObservableProperty]
    private ForumPostDetail? _selectedPost;

    public ForumViewModel(ForumService forumService)
    {
        _forumService = forumService;
    }

    [RelayCommand]
    private async Task LoadPostsAsync()
    {
        IsLoading = true;
        try
        {
            var result = await _forumService.GetPostsAsync(FilterType, FilterRegion, FilterTag, CurrentPage);
            Posts = new ObservableCollection<ForumPost>(result.Items);
            TotalPages = Math.Max(1, (int)Math.Ceiling(result.Total / (double)result.PageSize));
        }
        catch { }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task LoadRegionsAndTagsAsync()
    {
        try
        {
            var regions = await _forumService.GetRegionsAsync();
            Regions = new ObservableCollection<ServerRegion>(regions);

            var tags = await _forumService.GetTagsAsync();
            Tags = new ObservableCollection<ForumTag>(tags);
        }
        catch { }
    }

    [RelayCommand]
    private async Task LoadPostDetailAsync(string postId)
    {
        IsLoading = true;
        try
        {
            SelectedPost = await _forumService.GetPostDetailAsync(postId);
        }
        catch { }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task CreatePostAsync(CreatePostRequest request)
    {
        IsLoading = true;
        try
        {
            var (success, error, _) = await _forumService.CreatePostAsync(request);
            if (success)
            {
                CurrentPage = 1;
                await LoadPostsAsync();
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task AddReplyAsync((string postId, string content) args)
    {
        var (success, _) = await _forumService.AddReplyAsync(args.postId, args.content);
        if (success && SelectedPost != null)
        {
            await LoadPostDetailAsync(SelectedPost.Id);
        }
    }

    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (CurrentPage < TotalPages)
        {
            CurrentPage++;
            await LoadPostsAsync();
        }
    }

    [RelayCommand]
    private async Task PrevPageAsync()
    {
        if (CurrentPage > 1)
        {
            CurrentPage--;
            await LoadPostsAsync();
        }
    }

    [RelayCommand]
    private async Task ApplyFilterAsync()
    {
        CurrentPage = 1;
        await LoadPostsAsync();
    }
}
