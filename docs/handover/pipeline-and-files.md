# 파이프라인 & 핵심 파일 (`pipeline-and-files.md`)

> 원문 `AGENTS.md` §2·§4 통합. 2026-11-24 기준 실측된 Steam 상점 웹 API 및 DASH 다운로드 파이프라인과 핵심 소스 파일 목록이다.

## 1. 트레일러 다운로드 파이프라인

1. **`SteamStoreClient.ParseAppId`** — 숫자 또는 `…/app/<id>` 패턴(상점·커뮤니티·SteamDB·agecheck URL)에서 AppID 추출.
2. **`SteamStoreClient.GetTrailersAsync`** — `https://store.steampowered.com/api/appdetails?appids=<id>&filters=basic,movies&l=koreana`
   - 실측 응답 필드: `data.name`, `data.movies[]`(`id`, `name`, `thumbnail`, `dash_h264`, `dash_av1`, `hls_h264`, `highlight`).
3. **`TrailerDownloader.PickManifest`** — 선택 코덱의 MPD, 없으면 다른 코덱으로 폴백. 둘 다 없고 구형 `mp4.max`가 있으면 직접 다운로드.
4. **`DashManifestParser.Parse`** — 첫 Period의 video/audio Representation을 파싱, 세그먼트 URL을 전부 절대 URL로 펼침(이미지 썸네일 타일은 버림).
5. **`DashManifest.SelectVideo(maxHeight)` / `SelectAudio()`** — 최대 높이 이하 최고 해상도 + 최고 비트레이트 음성 선택.
6. **`TrailerDownloader.DownloadTrackAsync`** — init + 세그먼트를 **슬라이딩 윈도우(영상 6, 음성 3) 병렬 요청, 순서대로 기록**해 트랙별 fMP4(`*.video.part`, `*.audio.part`) 생성.
   - 세그먼트당 최대 4회 재시도(5xx/408/429/네트워크 오류, 지수 백오프).
   - 마지막 세그먼트만 404 허용(상세 계산식은 `architecture-and-rationale.md` 참고).
7. **`FfmpegMuxer.MuxAsync`** — `ffmpeg -i video -i audio -map 0:v:0 -map 1:a:0 -c copy -movflags +faststart -f mp4 out.part` → `File.Move`로 최종 파일 교체.

## 2. 핵심 파일 맵

| 경로 | 역할 |
| --- | --- |
| `SteamTrailerTool.Core/Services/SteamStoreClient.cs` | AppID 파싱, `appdetails` 파싱, 공유 `HttpClient`(`SharedHttp`) |
| `SteamTrailerTool.Core/Services/DashManifestParser.cs` | MPD 파서 (`$RepresentationID$` / `$Number%0Nd$` / `$Time$` / `$Bandwidth$`, `SegmentTimeline`, `BaseURL` 체인) |
| `SteamTrailerTool.Core/Services/TrailerDownloader.cs` | 트랙 다운로드, 진행률(비트레이트 가중), 병합/폴백 |
| `SteamTrailerTool.Core/Services/FfmpegMuxer.cs` | ffmpeg 탐색 및 `-c copy` 병합 |
| `SteamTrailerTool.Core/Services/FileNameHelper.cs` | Windows 파일명 정리, 중복 트레일러명 처리 |
| `steam trailer tool/ViewModels/MainWindowViewModel.cs` | 분석/다운로드/취소/전체선택/폴더 열기 |
| `steam trailer tool/ViewModels/TrailerItemViewModel.cs` | 항목별 체크·썸네일(`Bitmap` `Dispose`)·진행률 |
| `SteamTrailerTool.Cli/Program.cs` | CLI 인자 처리 |
| `SteamTrailerTool.Tests/` | 파서·URL·JSON·파일명·타임아웃 테스트(43개) |
