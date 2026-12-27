# 설계 의도 & 우회 사유 (`architecture-and-rationale.md`)

> 원문 `AGENTS.md` §1(대상/저장소 정책)·§3 통합.

## 1. 대상 성격 및 API 고정 기준

- 게임 모드가 아니라 Steam 상점 웹 API 클라이언트이므로 게임 버전 고정(Build ID, DepotDownloader, `.acf` 차단)과 Mono/Il2Cpp 백엔드는 **해당 없음**.
- 대신 고정되어야 하는 것은 **Steam 상점 API 응답 형식**이며, 2026-11-24 기준 실측 형식을 `pipeline-and-files.md`에 기록했다.
- **원격 저장소 규칙:**
  - `origin`: `https://github.com/magjangin/steam-trailer-tool` (공개, `main`)
  - `local`: `H:\local-repos\steam trailer tool.git` (로컬 백업 bare 레포, 형제 도구와 같은 규칙)
  - 커밋 후 두 곳 모두 푸시할 것.

## 2. 기술적 설계 의도 & 우회 사유 (Rationale)

- **HTML 스크래핑 대신 `appdetails` API:** 현재 상점 페이지는 React로 렌더링되어 영상 URL이 초기 HTML에 없다. API는 출시 전 게임(Muse Dash 2, "출시 예정")도 `movies`를 돌려준다.
- **HLS가 아닌 DASH 사용:** 같은 CDN 경로에 `hls_264_master.m3u8`도 있지만 H.264만 제공하고, HLS 마스터는 `FRAME-RATE=30`으로 표기된다(DASH는 `60/1`, 실제 파일도 60fps). DASH는 H.264/AV1 둘 다 있고 `SegmentTemplate` 구조가 단순해 ffmpeg 없이도 직접 받을 수 있다. `HlsH264Url`은 모델에만 보관하고 사용하지 않는다.
- **ffmpeg의 DASH demuxer에 맡기지 않고 직접 다운로드:** ffmpeg 없는 환경에서도 동작하게 하고, 진행률·취소·재시도·병렬 다운로드를 직접 제어하기 위함. ffmpeg는 최종 `-c copy` 병합에만 선택적으로 사용.
- **init + 세그먼트 단순 이어붙이기:** Steam 세그먼트는 fMP4(`moof`/`mdat`)라 이어 붙이면 그 자체로 재생 가능한 fragmented MP4가 된다. 그래서 ffmpeg가 없을 때 `.video.mp4`/`.audio.m4a`를 그대로 남겨도 재생된다.
- **세그먼트 개수 = `ceil(전체 길이 × timescale / duration − 1e-6)`:** `75.3s/3s → 26개`. 정확히 나눠떨어지는 경우 부동소수 오차로 1개 더 붙지 않게 epsilon을 둔다. 그래도 마지막 세그먼트가 실제로 없을 수 있어 **마지막 세그먼트만 404를 허용**한다.
- **MPD URL의 `?t=` 쿼리:** 캐시 버스터라 세그먼트 상대 경로 해석 시 버려져도 된다(`new Uri(base, relative)`가 쿼리를 버림). 실측으로 세그먼트 200 응답 확인.
- **`.part` 원자적 저장:** 실패·취소 시 `.part`를 지워 깨진 mp4가 남지 않게 한다(형제 레포 `soundcloud tool`과 같은 규칙).
- **Core / GUI / CLI 분리:** Avalonia는 WinExe라 콘솔 출력·대기가 불편하므로 CLI를 별도 콘솔 프로젝트(`steam-trailer.exe`)로 분리했다. 로직은 전부 `SteamTrailerTool.Core`에 있다.
- **기본 저장 폴더:** GUI·CLI 모두 `%USERPROFILE%\Downloads\SteamTrailer_Downloads`. 형제 도구(`soundcloud tool` → `Downloads\SoundCloud_Downloads`, `youtube tool` → `Downloads\YouTube_Downloads`)와 같은 규칙이므로 바꾸지 말 것 (초기 버전에서 `Videos\Steam Trailers`로 했다가 사용자 요청으로 수정).
- **파일명 규칙:** `게임명 - 트레일러명 [높이p 코덱].mp4`. 같은 앱 안에서 트레일러명이 겹치면(대소문자 무시) `(트레일러ID)`를 붙인다.
  겹침은 파일명으로 정리한 뒤에 보고, 이름이 길면 ID가 아니라 이름 쪽을 자른다(2026-12-27, `-rs`판과 같은 규칙). 전에는 ID가 잘려 뒤엣것이 "이미 있음"으로 빠졌다.
