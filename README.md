# Beast Cannon

12종의 에코-메카 동물 로봇이 파괴 가능한 2D 자연 지형(절벽·호수·바다·바위·나무·덤불)에서 맞붙는 턴제 포병 액션 게임입니다.

## 주요 특징

- **12종 로봇 & 고유 기믹**: 사자, 기린, 코끼리, 거북이, 카멜레온, 표범, 독수리, 코뿔소, 악어, 늑대(새끼 늑대 소환), 두더지(땅굴 굴착), 상어(수중 기동 & 무혈 출혈 알림 DoT)
- **전투 모드**: `1v1`, `2v2`, `3팀(1v1v1)`, `4인 FFA` (4단계 오프라인 AI)
- **4종 파괴형 지형 맵**: `emerald_cliff`, `mangrove_isles`, `highland_falls`, `volcanic_springs`
- **날씨·바람·지형 연쇄 반응**: 15초 턴 타이머, 풍향/풍속(`-10..+10`), 날씨 예보(`맑음`/`소나기`/`돌풍`/`만조`/`간조`), 바위 붕괴/굴림, 나무/덤불 연소
- **100% 오프라인·무권한 보안 설계**: `INTERNET` 권한 제거, `allowBackup="false"`, 엄격한 CSP(`connect-src 'none'`), Web Audio API 절차적 사운드 합성

## 모바일 Android APK 다운로드 및 설치

1. GitHub 저장소의 **Releases** 탭에서 최신 `beast-cannon-v*.apk` 파일을 다운로드합니다. (또는 **Actions → Build Android APK** 워크플로우 아티팩트에서 다운로드)
2. 안드로이드 기기에서 APK 파일을 실행해 설치합니다.
   - `minSdkVersion 23` (Android 6.0 이상) 지원
   - 영구 PKCS12 키스토어(`keystore/beast-cannon-release.p12`) 기반 v1 + v2 서명 적용 — 이후 업데이트 시 삭제 없이 덮어쓰기 설치 가능
3. 가로 모드(`sensorLandscape`) 전용으로 실행됩니다.

## 모바일 웹 개발 & APK 동기화

```bash
npm install
npm run dev         # 로컬 모바일 웹 개발 서버 (http://localhost:5173)
npm run typecheck   # TypeScript 타입 검사
npm run build       # dist/ 프로덕션 번들 빌드
npm run cap:sync    # dist/ -> android/app/src/main/assets/public 동기화
```

Android APK 빌드는 로컬 Android SDK 설치 없이 `.github/workflows/build-apk.yml`을 통해 GitHub Actions에서 자동 빌드·서명·검증됩니다. `v*` 태그 푸시 시 GitHub Release가 자동 생성됩니다.

## .NET 8 시뮬레이션 코어 & 서버

```bash
dotnet test tests/BeastCannon.Core.Tests
dotnet run --project src/BeastCannon.Server
```

## 에셋·모션 프리뷰

`preview/` 디렉토리의 정적 웹 프리뷰로 12종 로봇 모션 및 HUD를 확인할 수 있습니다.

```bash
cd preview && python3 -m http.server 8080
```
