# Dead Ends & 주의사항 (`dead-ends.md`)

> 원문 `AGENTS.md` §5. 시도했다가 버린 접근법, API/UI/문서 함정 및 재작업 방지 규칙.

1. **`appdetails`의 `mp4`/`webm` 필드:** 2025년 이전 형식. 2026-11 현재 구작(Muse Dash `774171`)까지 전부 `dash_*`/`hls_h264`로 바뀌었고 `mp4`/`webm`은 응답에 없다. 혹시 남은 앱을 위해 `LegacyMp4Url` 경로만 유지.
2. **`filters=movies` 단독 호출:** 게임 이름이 오지 않는다. 반드시 `filters=basic,movies`를 사용해야 `data.name`을 받을 수 있다.
3. **PowerShell 5.1로 UI Automation 스크립트 실행 시:** 스크립트에 한글/이모지 버튼 이름이 있으면 UTF-8 **BOM**이 없을 때 깨져서 요소를 못 찾는다. 앱 첫 실행은 창 생성까지 4초 이상 걸릴 수 있어 `MainWindowHandle`이 `0`으로 나온다(대기 후 재시도 필요).
4. **Fluent 기본 강조색(보라):** 체크박스가 보라색으로 떠서 `App.axaml`에서 `ColorPaletteResources Accent="#1A9FFF"`(Steam 파랑)로 덮었다.
5. **README 배지를 shields.io URL로 직접 걸기:** GitHub 이미지 프록시(camo)가 일부 배지에 504를 계속 반환해 깨진 이미지로 표시됐다(2026-11-24). shields.io SVG를 `docs/badges/`에 저장하고 상대 경로로 참조한다. 버전을 올리면 `version.svg`도 다시 받을 것.
6. **README 스크린샷(`docs/screenshot.png`) 개인정보 노출:** 저장 경로에 Windows 사용자 이름이 보이므로 공개 전에 `User`로 가렸다. 다시 찍을 때도 똑같이 처리할 것.
7. **`appdetails` 요청 제한(429):** 짧은 시간에 많이 부르면 429가 발생한다. 클라이언트는 메시지만 띄우고 자동 재시도하지 않는다.
8. **탐색기 `/select`는 `ArgumentList`로 넘기지 않는다 (2026-12-26):** 공백이 든 경로면 `"/select,경로"` 전체가 따옴표로 묶여 탐색기가 문서 폴더를 연다(실측). `Arguments`에 `/select,"경로"`처럼 경로만 따옴표로 묶어 넘긴다.
