using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using steam_trailer_tool.ViewModels;

namespace steam_trailer_tool;

public partial class MainWindow : Window
{
    private bool _isPickingFolder;
    private bool _isClosed;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainWindowViewModel();
    }

    private async void SelectFolder_Click(object? sender, RoutedEventArgs e)
    {
        if (_isPickingFolder || _isClosed)
        {
            return;
        }

        _isPickingFolder = true;
        try
        {
            var topLevel = GetTopLevel(this);
            if (topLevel is null)
            {
                return;
            }

            var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "트레일러 저장 폴더 선택",
                AllowMultiple = false
            });

            if (!_isClosed && folders.Count > 0 && DataContext is MainWindowViewModel vm)
            {
                var localPath = folders[0].TryGetLocalPath();
                if (!string.IsNullOrEmpty(localPath))
                    vm.SaveFolderPath = localPath;
                else if (folders[0].Path is { IsAbsoluteUri: true, IsFile: true } uri)
                    vm.SaveFolderPath = uri.LocalPath;
            }
        }
        catch (Exception ex)
        {
            if (!_isClosed && DataContext is MainWindowViewModel vm)
            {
                vm.StatusMessage = $"❌ 폴더 선택 실패: {ex.Message}";
            }
        }
        finally
        {
            _isPickingFolder = false;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _isClosed = true;
        if (DataContext is IDisposable disposable)
        {
            disposable.Dispose();
        }

        base.OnClosed(e);
    }
}
