# 빌드 · 배포 · 검증 이력 (`build-and-verification.md`)

> 원문 `AGENTS.md` §1(기술 스택·검증 이력)·§6 통합.

## 1. 기술 스택 및 버전

- **런타임/타겟:** `.NET 10.0` (`net10.0`, `win-x64`)
- **UI/MVVM:** `Avalonia` 12.2.2, `CommunityToolkit.Mvvm` 8.4.2
- **테스트:** `xUnit` 2.9.3 (`SteamTrailerTool.Tests/`, 43개 테스트)
- **앱 버전:** `1.0.0`

## 2. 빌드 · 테스트 · Publish 명령

사용자가 실행하는 파일은 `publish\steam trailer tool.exe`(GUI)와 `publish\steam-trailer.exe`(CLI)다(`soundcloud tool`과 같은 위치). **코드를 고치면 `publish`까지 다시 할 것.**

```powershell
dotnet build "steam trailer tool.slnx"
dotnet test SteamTrailerTool.Tests
# 단일 EXE (publish\steam trailer tool.exe, publish\steam-trailer.exe)
dotnet publish "steam trailer tool/steam trailer tool.csproj" -c Release -o publish
dotnet publish SteamTrailerTool.Cli -c Release -o publish
```

- **ffmpeg 동봉:** 배포 시 `ffmpeg`를 함께 넣고 싶으면 `ffmpeg.exe`를 exe 옆(`publish/`)에 두면 자동 인식된다.
- **Git 제외 경로:** `publish/`와 (구버전 CLI 출력 위치였던) `downloads/`는 `.gitignore` 처리됨.

## 3. 실기 검증 이력 (2026-11-24)

- **Muse Dash 2 (AppID `4839390`):**
  - CLI·GUI 모두 1080p60 H.264 + AAC 192k, 75.3초 전체 길이 mp4 저장 확인.
  - `ffmpeg -f null` 전체 디코딩 오류 없음.
  - 같은 트레일러 AV1 720p 저장 확인.
- **Muse Dash (AppID `774171`):**
  - 360p를 ffmpeg 없는 환경(`PATH` 제거)에서 영상(`.video.mp4`)/음성(`.audio.m4a`) 분리 저장 확인.
- **GUI 자동화 검증:**
  - Windows UI Automation(`ValuePattern`/`InvokePattern`)으로 입력→분석→다운로드를 실제 조작해 확인.
- **Publish 산출물 검증:**
  - 2026-11-24 `publish` exe로 GUI 분석·CLI 목록 조회 확인.
