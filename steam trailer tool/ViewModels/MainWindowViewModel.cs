using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SteamTrailerTool.Core.Models;
using SteamTrailerTool.Core.Services;

namespace steam_trailer_tool.ViewModels;

public partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    private static readonly int?[] QualityHeights = [null, 1080, 720, 480, 360];

    private readonly SteamStoreClient _store = new();
    private readonly TrailerDownloader _downloader = new();
    private CancellationTokenSource? _operationCts;
    private bool _disposed;

    public MainWindowViewModel()
    {
        // 형제 도구(soundcloud tool → SoundCloud_Downloads, youtube tool → YouTube_Downloads)와 같은 규칙
        SaveFolderPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads",
            "SteamTrailer_Downloads");
        var ffmpeg = FfmpegMuxer.Locate();
        FfmpegStatus = ffmpeg is null
            ? "⚠ ffmpeg 없음 — 영상(.video.mp4)과 음성(.audio.m4a)이 따로 저장됩니다"
            : $"✔ ffmpeg: {ffmpeg}";
    }

    public AvaloniaList<TrailerItemViewModel> Trailers { get; } = [];

    public string[] CodecOptions { get; } = ["H.264 (호환성 좋음)", "AV1 (용량 작음)"];

    public string[] QualityOptions { get; } = ["최고 화질", "1080p 이하", "720p 이하", "480p 이하", "360p 이하"];

    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "Steam 상점 페이지 주소(또는 AppID)를 넣고 [분석하기]를 누르세요.";

    [ObservableProperty]
    private double _progressValue;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isInfoLoaded;

    [ObservableProperty]
    private string _appTitle = string.Empty;

    [ObservableProperty]
    private string _saveFolderPath;

    [ObservableProperty]
    private int _selectedCodecIndex;

    [ObservableProperty]
    private int _selectedQualityIndex;

    [ObservableProperty]
    private bool _skipExisting = true;

    [ObservableProperty]
    private bool _saveThumbnail;

    [ObservableProperty]
    private string _ffmpegStatus;

    public bool IsIdle => !IsBusy;

    [RelayCommand]
    private async Task AnalyzeAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var appId = SteamStoreClient.ParseAppId(InputText);
        if (appId is null)
        {
            StatusMessage = "❌ Steam 상점 주소(…/app/숫자/…) 또는 AppID 숫자를 입력하세요.";
            return;
        }

        using var cts = BeginOperation();
        try
        {
            StatusMessage = $"🔍 AppID {appId} 트레일러 정보를 가져오는 중…";
            ProgressValue = 0;
            ClearTrailers();

            var app = await _store.GetTrailersAsync(appId.Value, ct: cts.Token);
            if (_disposed)
            {
                return;
            }

            var stems = FileNameHelper.BuildStems(app);
            AppTitle = $"{app.AppName}  (AppID {app.AppId})";

            var items = new List<TrailerItemViewModel>(app.Trailers.Count);
            for (var i = 0; i < app.Trailers.Count; i++)
            {
                var t = app.Trailers[i];
                items.Add(new TrailerItemViewModel(t, stems[t.Id], i + 1) { IsSelected = t.HasAnySource });
            }
            Trailers.AddRange(items);

            IsInfoLoaded = true;
            StatusMessage = app.Trailers.Count == 0
                ? "ℹ 이 게임에는 등록된 트레일러가 없습니다."
                : $"✅ 트레일러 {app.Trailers.Count}개를 찾았습니다. 받을 항목을 고르고 [다운로드]를 누르세요.";

            await LoadThumbnailsAsync(cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (!_disposed)
            {
                StatusMessage = "⏹ 취소되었습니다.";
            }
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                StatusMessage = $"❌ 분석 실패: {ErrorText.Of(ex)}";
            }
        }
        finally
        {
            EndOperation(cts);
        }
    }

    private async Task LoadThumbnailsAsync(CancellationToken ct)
    {
        using var gate = new SemaphoreSlim(4);
        var tasks = Trailers.ToList().Select(async item =>
        {
            if (item.Info.ThumbnailUrl is null || _disposed)
            {
                return;
            }

            await gate.WaitAsync(ct);
            try
            {
                if (_disposed) return;
                var bytes = await _store.GetBytesAsync(item.Info.ThumbnailUrl, ct);
                if (_disposed) return;
                var bmp = await Task.Run(() =>
                {
                    using var ms = new MemoryStream(bytes);
                    return Bitmap.DecodeToWidth(ms, 352);
                }, ct);
                if (_disposed)
                {
                    bmp.Dispose();
                    return;
                }
                item.Thumbnail = bmp;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // 썸네일은 부가 정보이므로 실패해도 무시
            }
            finally
            {
                gate.Release();
            }
        });

        await Task.WhenAll(tasks);
    }

    [RelayCommand]
    private async Task DownloadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var targets = Trailers.Where(t => t.IsSelected).ToList();
        if (targets.Count == 0)
        {
            StatusMessage = "❌ 받을 트레일러를 하나 이상 선택하세요.";
            return;
        }

        var options = new DownloadOptions(
            SaveFolderPath,
            SelectedCodecIndex == 1 ? VideoCodec.Av1 : VideoCodec.H264,
            QualityHeights[Math.Clamp(SelectedQualityIndex, 0, QualityHeights.Length - 1)],
            SkipExisting: SkipExisting,
            SaveThumbnail: SaveThumbnail);

        using var cts = BeginOperation();
        var ok = 0;
        var failed = 0;

        try
        {
            for (var i = 0; i < targets.Count; i++)
            {
                var item = targets[i];
                var baseFraction = (double)i / targets.Count;
                item.StatusText = "준비 중…";
                item.ProgressValue = 0;

                // Progress<T>는 UI 스레드의 SynchronizationContext로 마샬링된다. 1% 단위로만 갱신해 UI 부하를 줄인다.
                var lastPct = -1;
                var progress = new Progress<DownloadProgress>(p =>
                {
                    if (_disposed)
                    {
                        return;
                    }

                    var pct = (int)(p.Fraction * 100);
                    if (pct == lastPct && p.Fraction < 1)
                    {
                        return;
                    }

                    lastPct = pct;
                    item.ProgressValue = p.Fraction * 100;
                    item.StatusText = p.Message;
                    ProgressValue = (baseFraction + p.Fraction / targets.Count) * 100;
                    StatusMessage = $"⬇ [{i + 1}/{targets.Count}] {item.Info.Name} — {p.Message}";
                });

                try
                {
                    var result = await _downloader.DownloadAsync(item.Info, item.FileStem, options, progress, cts.Token);
                    if (_disposed)
                    {
                        return;
                    }

                    item.ProgressValue = 100;
                    item.SavedFilePath = result.Files.FirstOrDefault();
                    item.StatusText = result.Skipped
                        ? $"⏭ 건너뜀 ({result.Description})"
                        : result.Muxed
                            ? $"✔ 완료 ({result.Description})"
                            : "✔ 완료 (영상/음성 분리 저장)";
                    ok++;
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested)
                {
                    if (!_disposed)
                    {
                        item.StatusText = "⏹ 취소됨";
                    }

                    throw;
                }
                catch (Exception ex)
                {
                    if (!_disposed)
                    {
                        item.StatusText = $"❌ {ErrorText.Of(ex)}";
                    }

                    failed++;
                }
            }

            if (_disposed)
            {
                return;
            }

            ProgressValue = 100;
            StatusMessage = failed == 0
                ? $"🎉 {ok}개 저장 완료 → {SaveFolderPath}"
                : $"⚠ {ok}개 성공, {failed}개 실패. 항목별 상태를 확인하세요.";
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (!_disposed)
            {
                StatusMessage = $"⏹ 취소되었습니다. ({ok}개 저장됨)";
            }
        }
        finally
        {
            EndOperation(cts);
        }
    }

    [RelayCommand]
    private void Cancel() => _operationCts?.Cancel();

    [RelayCommand]
    private void SelectAll()
    {
        var target = Trailers.Any(t => !t.IsSelected);
        foreach (var t in Trailers)
        {
            t.IsSelected = target;
        }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(SaveFolderPath);
            using var _ = Process.Start(new ProcessStartInfo(SaveFolderPath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ 폴더 열기 실패: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RevealTrailerFile(TrailerItemViewModel? item)
    {
        if (item is null || string.IsNullOrEmpty(item.SavedFilePath) || !File.Exists(item.SavedFilePath))
        {
            OpenFolder();
            return;
        }

        try
        {
            // ArgumentList로 넘기면 "/select,경로" 전체가 따옴표로 묶여, 공백이 든 경로에서 탐색기가 문서 폴더를 연다. 경로만 따옴표로 묶는다.
            using var _ = Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{item.SavedFilePath}\"") { UseShellExecute = false });
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ 파일 위치 열기 실패: {ex.Message}";
        }
    }

    private CancellationTokenSource BeginOperation()
    {
        var cts = new CancellationTokenSource();
        _operationCts = cts;
        IsBusy = true;
        return cts;
    }

    private void EndOperation(CancellationTokenSource cts)
    {
        if (ReferenceEquals(_operationCts, cts))
        {
            _operationCts = null;
        }

        if (!_disposed)
        {
            IsBusy = false;
        }
    }

    private void ClearTrailers()
    {
        foreach (var t in Trailers)
        {
            t.Dispose();
        }

        Trailers.Clear();
        IsInfoLoaded = false;
        AppTitle = string.Empty;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _operationCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 작업 종료 직후 이미 해제됨
        }
        ClearTrailers();
        GC.SuppressFinalize(this);
    }
}
