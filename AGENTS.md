# Steam Trailer Tool (`AGENTS.md`)

Steam 상점 페이지 트레일러를 재인코딩 없이 원본 스트림 그대로 `.mp4`로 저장하는 GUI(Avalonia) + CLI 도구다(앱 버전 `1.0.0`).
`.NET 10.0` (`net10.0`, `win-x64`), `Avalonia` 12.2.2, `CommunityToolkit.Mvvm` 8.4.2, `xUnit` 2.9.3 기반이며, 게임 모드가 아니므로 Build ID/`.acf`/Mono·IL2CPP 백엔드는 해당 없다(대신 2026-11-24 기준 Steam 상점 `appdetails` API 응답 형식을 기준으로 삼는다).
2026-11-24 Muse Dash 2(`4839390`, 1080p60 H.264+AAC / AV1 720p)·Muse Dash(`774171`, ffmpeg 미설치 분리 저장)·GUI UI Automation·`publish` exe 동작 검증을 완료했다.

## 핵심 불변 규칙 (Always-On Invariants)

1. **API & 코덱 정책:** 초기 HTML 스크래핑 대신 `filters=basic,movies`를 포함한 `appdetails` API를 사용하고, 60fps·H.264/AV1·직접 분할 다운로드가 가능한 DASH(`dash_h264`/`dash_av1`)를 우선 사용한다(`hls_h264` 미사용, 구형 `mp4.max`는 폴백만 유지).
2. **Core / GUI / CLI 분리:** 모든 다운로드·파싱·머징 로직은 `SteamTrailerTool.Core`에 두고 Avalonia GUI와 콘솔 CLI(`steam-trailer.exe`)가 공유한다.
3. **세그먼트 다운로드 & 원자적 저장:** init + 세그먼트를 슬라이딩 윈도우(영상 6, 음성 3, 세그먼트당 최대 4회 재시도)로 `.part` 파일에 기록하고, 마지막 세그먼트만 404를 허용한다. ffmpeg가 없으면 `.video.mp4`/`.audio.m4a`로 남긴다.
4. **기본 저장 경로 & 파일명 고정:** 기본 저장 폴더는 `%USERPROFILE%\Downloads\SteamTrailer_Downloads`를 유지한다(형제 레포 규칙). 파일명은 `게임명 - 트레일러명 [높이p 코덱].mp4`(중복 시 `(트레일러ID)` 추가).
5. **코드 수정 후 Publish 필수:** 사용자가 실행하는 바이너리는 `publish\steam trailer tool.exe`와 `publish\steam-trailer.exe`이므로 코드 변경 시 반드시 `publish`까지 갱신한다.
6. **원격 저장소 이중 푸시:** 작업 커밋 후 공개 `origin`(`https://github.com/magjangin/steam-trailer-tool`, `main`)과 로컬 백업 `local`(`H:\local-repos\steam trailer tool.git`) 두 곳 모두 푸시한다.
7. **README 배지·스크린샷 위생:** shields.io 배지는 `docs/badges/*.svg` 로컬 파일을 참조하고(버전 변경 시 `version.svg` 갱신), 스크린샷에는 Windows 사용자 이름이 노출되지 않게 `User`로 마스킹한다.

## 빌드 · 테스트 · 실행

```powershell
dotnet build "steam trailer tool.slnx"
dotnet test SteamTrailerTool.Tests
dotnet publish "steam trailer tool/steam trailer tool.csproj" -c Release -o publish
dotnet publish SteamTrailerTool.Cli -c Release -o publish
```

- **실행·배포 산출물:** `publish\steam trailer tool.exe`(GUI), `publish\steam-trailer.exe`(CLI). `ffmpeg.exe`를 같은 폴더(`publish\`)에 두면 자동 인식된다. (`publish/`, `downloads/`는 `.gitignore` 대상)

## 상세 문서 라우팅 (`docs/handover/`)

| 문서 | 다루는 내용 |
| --- | --- |
| [pipeline-and-files.md](docs/handover/pipeline-and-files.md) | 7단계 트레일러 다운로드 파이프라인, `appdetails` 실측 필드, 핵심 소스 파일 맵 |
| [architecture-and-rationale.md](docs/handover/architecture-and-rationale.md) | API/DASH 선택 이유, fMP4·세그먼트 개수 공식·`.part` 원자 저장, 폴더/파일명/원격 저장소 정책 |
| [dead-ends.md](docs/handover/dead-ends.md) | 구형 `mp4`/`webm` 폐기, `filters=movies` 함정, PS 5.1 BOM/UI Automation, 테마/배지/429 주의사항 |
| [build-and-verification.md](docs/handover/build-and-verification.md) | 기술 스택·버전, 빌드·테스트·publish 명령, 2026-11-24 실기·자동화 검증 이력 |

## 취소와 시간 초과 구분 (2026-12-24)

- `HttpClient`의 응답 시간 초과도 `OperationCanceledException`(`TaskCanceledException`)으로 온다. 그대로 잡으면 사용자가 누르지도 않은 "취소"로 알리게 된다.
- 그래서 취소는 `catch (OperationCanceledException) when (토큰.IsCancellationRequested)`로만 잡고, 나머지는 일반 `catch`에서 GUI는 `ErrorText.Of(ex)`(`ViewModels/ErrorText.cs`), CLI(`SteamTrailerTool.Cli/Program.cs`)는 시간 초과 안내 문구(종료 코드 `1`)로 알린다. 썸네일 저장(`TrailerDownloader.SaveThumbnailIfRequestedAsync`)도 동일하게 시간 초과는 무시하고 본 영상 결과를 유지한다.

## 성능 (2026-12-31)

- 트레일러 목록을 `<ScrollViewer><ItemsControl>`에서 `<ListBox>`(`Grid.Row="1"`)로 바꿔 가상화를 복원했다(카드 외형과 8px 간격 유지).
- `Trailers`를 `AvaloniaList<TrailerItemViewModel>`로 바꿔 `AddRange` 벌크 갱신을 적용하고, 썸네일 디코딩을 백그라운드 `Bitmap.DecodeToWidth(ms, 352)`로 이동했다(`Dispose()` 취소 시 `ObjectDisposedException` 방어 포함).
