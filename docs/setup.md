# 실행 준비와 기기 테스트 안내

코드로 할 수 없는 일(Unity 에디터, Cloudflare, API 키, Quest 빌드)을 순서대로 정리했다. 구현 범위와 규격은 [기능 명세서](spec.md)를 따른다.

## 지금 상태

- 구현 범위: P0 전체와 P1(F-06, F-12, F-14). F-13은 Quest 캐스트 기능을 쓰므로 코드가 없다. F-16, F-17은 하지 않았다.
- 중계 서버(worker/)는 단위 테스트를 통과했다. 실제 배포와 실제 Claude 호출은 아직 하지 않았다.
- Unity 코드는 엔진 API 기준으로 컴파일만 확인했다. 에디터와 Quest에서 실행해 본 적은 없다. 셰이더 4개와 에디터 자동 설정 스크립트는 컴파일도 확인하지 못했다.

## 할 일 (순서대로)

### 1. Unity에서 열기

- [ ] `feature/polish` 브랜치를 체크아웃하고 Unity 6000.6으로 연다.
- [ ] `Assets/Scenes/Main.unity`가 자동으로 생겼는지 확인한다. 없으면 메뉴 **Constellation > Setup (씬과 설정 만들기)** 를 누른다.
- [ ] Console에 컴파일 오류나 셰이더 오류가 없는지 본다. 오류가 있으면 메시지를 그대로 남겨 둔다.
- [ ] **File > Build Profiles**에서 Main 씬이 목록 첫 줄에 체크되어 있는지 확인한다.

### 2. 에디터에서 흐름 확인

Main 씬을 열고 Play 한다. 헤드셋 없이 아래 키로 손을 흉내 낼 수 있다. PC(Windows·macOS) 빌드에서도 헤드셋의 손 추적이 없을 때만 같은 조작이 된다(Quest 링크로 연결했으면 진짜 손이 우선, Quest 안드로이드 빌드에는 들어가지 않는다).

| 입력 | 동작 |
| --- | --- |
| H | 손 숨기기 / 보이기 (기본은 보임) |
| 화살표 키, 마우스 가운데 버튼 드래그 | 둘러보기 (헤드셋이 없을 때만) |
| 마우스 이동 | 오른손 위치 |
| 마우스 휠 | 손까지의 거리 |
| 마우스 왼쪽 버튼 | 핀치 |
| Space (누르고 있기), 마우스 오른쪽 클릭 | 양손 모으기 (오른쪽 클릭은 꺼짐 → 떨어짐 → 모음 순서로 바뀜) |
| Z | 되돌리기(마지막 선 취소) |
| X | 이은 선 모두 지우기 |

- [ ] H를 누르면 대기 화면에서 키워드 선택으로 넘어간다.
- [ ] 아이콘 하나를 클릭하면 별이 나타난다.
- [ ] 별을 클릭해 3개 이상 잇고 Space를 누르고 있으면 결과 화면까지 간다(서버 연결 전에는 폴백 이야기가 나온다).
- [ ] 한글이 네모로 보이지 않는다.

### 3. Unity가 만든 파일 커밋

- [ ] `Assets/Scenes/Main.unity`와 `.meta`
- [ ] Unity가 고친 `.meta` 파일들과 `Assets/Resources/ConstellationConfig.asset`
- [ ] `ProjectSettings/GraphicsSettings.asset`, `ProjectSettings/EditorBuildSettings.asset`

### 4. 계정과 키

- [ ] Cloudflare 계정을 만든다(무료 플랜).
- [ ] [Anthropic 콘솔](https://console.anthropic.com/)에서 API 키를 발급하고 월 지출 한도를 건다.

### 5. 중계 서버 배포

[worker/README.md](../worker/README.md)를 따른다.

- [ ] `npm install`, `npx wrangler login`
- [ ] 시크릿 등록: `ANTHROPIC_API_KEY`, `APP_SHARED_TOKEN`
- [ ] (QR 카드를 쓸 때만) `npx wrangler kv namespace create CARDS`를 실행하고, 나온 id를 `wrangler.toml`의 주석 블록에 넣어 주석을 푼다.
- [ ] `npm run deploy`로 배포하고 주소를 적어 둔다.
- [ ] README의 curl 예시로 실제 이야기가 오는지 확인한다.

### 6. 앱에 주소와 토큰 넣기

- [ ] `Assets/Data/constellation_secrets.example.json`을 `Assets/Resources/constellation_secrets.json`으로 복사한다.
- [ ] `workerUrl`에 Worker 주소, `appToken`에 `APP_SHARED_TOKEN`과 같은 값을 넣는다.
- [ ] 이 파일은 `.gitignore`에 들어 있다. 커밋 목록에 보이지 않는지 확인한다.

### 7. Quest 3 빌드

- [ ] Build Profiles에서 Android로 전환한다.
- [ ] **Project Settings > XR Plug-in Management > Android**에서 OpenXR이 켜져 있고, OpenXR 기능 중 Hand Tracking Subsystem과 Meta Quest Support가 켜져 있는지 확인한다(저장소 설정상 켜져 있다).
- [ ] Quest를 개발자 모드로 연결하고 Build And Run 한다.
- [ ] Quest 설정에서 손 추적이 켜져 있는지 확인한다.

### 8. 기기 테스트

[기능 명세서의 테스트 체크리스트](spec.md#테스트-체크리스트)를 돌린다. 아래 값을 조정하며 맞춘다.

## 기기에서 조정할 설정값

Unity 쪽 값은 모두 `Assets/Resources/ConstellationConfig.asset`에 있다(인스펙터에서 수정).

| 구분 | 항목 | 초깃값 |
| --- | --- | --- |
| 핀치 | `pinchStartDistance` / `pinchEndDistance` | 0.022 / 0.04 m |
| 별 잡기 | `starGrabRadius`, `starHintRange` | 0.05 m, 0.1 m |
| 별 잡기 | `selectWhileDragging`, `dragSnapAngle`, `dragSnapDepthTolerance` | 켬, 5도, 0.3m |
| 키워드 | `keywordGrabRadius` | 0.09 m |
| 손 표시 | `handFingerWidth`, `handPalmOpacity` | 0.013 m, 0.14 |
| 손 표시 | `pinchHintRange` (빛이 모이기 시작하는 거리) | 0.06 m |
| 손 표시 | `handColor`, `thumbTipColor`, `indexTipColor` | 민트, 분홍, 연두 |
| 소리 | `pinchVolume` | 0.3 |
| 소리 | `enableNatureAmbience`, `natureVolume` | 켬, 0.6 |
| 소리 | `cricketsVolume`, `windVolume`, `waterVolume` | 0.8, 0.55, 0.35 |
| 소리 | `ambientVolume`, `ambientDuckedVolume`, `effectVolume` | 0.35, 0.12, 0.7 |
| 소리 | `cricketsClip`, `windClip`, `waterClip` | 비어 있음(코드로 만든 소리 사용) |
| 초보 안내 | `enableGestureGuide`, `firstGuideDelaySeconds`, `pinchGuideDelaySeconds`, `finishGuideDelaySeconds` | 켬, 1.5초(처음 하는 동작), 5초(해 본 동작), 5초 |
| 결과 화면 | `choiceWaitForNarrationSeconds` | 30초: 낭독이 끝난 뒤 고르기 버튼을 띄우되, 이보다 오래 기다리지는 않는다 |
| 초보 안내 | `missHintCount`, `grabAssistPerMiss` | 2번, 0.2 |
| 초보 안내 | `enableFinishButton`, `finishButtonDrop`, `finishButtonRadius` | 끔, 9°, 0.06 m |
| 양손 모으기 | `handsTogetherDistance` / `handsTogetherReleaseDistance` | 0.11 / 0.2 m |
| 양손 모으기 | `handsTogetherHoldSeconds` | 0.7초 |
| 되돌리기 | `undoGesture` | Fist(기본): 양손으로 별을 잇고, 오른손 주먹을 쥐었다 펴면(`fistUndoMinSeconds` 0.35초 이상) 마지막 별 지우기, `clearHoldSeconds`(1.5초) 넘게 쥐면 전부 지움. 왼손 주먹을 `backHoldSeconds`(1초) 쥐고 있으면 이전 단계로 돌아감(별 잇기·결과 → 종류 고르기, 종류 고르기 → 모드 고르기, 진짜 별자리 따라 잇기 → 별자리 고르기). 다른 선택지: LeftPinch(오른손으로 잇고 왼손 핀치로 취소), PalmSwipe, MiddlePinch |
| 별 잇기 | `selectWhileDragging` | 켬: 핀치한 채 끌어서 놓은 별로 잇는다. 지나가는 별은 잇지 않는다. 이미 그은 구간을 다시 지나도 선은 하나만 보인다 |
| 별 간격 | `candidateStarCount` / `starRows` / `starMinSeparation` | 63개 / 7줄 / 9도 (흔들기 `starJitter` 0.45, 너무 붙으면 다시 흔든다) |
| 다시 만들기 | `enableRedoChoice` / `maxRedoCount` / `choiceTimeoutSeconds` | 켬 / 0(제한 없음) / 20초: 결과 화면에서 '남기기'를 골라야 카드·모두의 하늘에 올라간다. '다시 만들기'는 올리지 않고 별자리 종류 고르기로 돌아간다. 고르지 않으면 20초 뒤 '남기기' |
| 되돌리기 | `undoSwipeSpeed` / `undoSwipeDistance` | 1.0 m/s / 0.22 m |
| 손 인식 | `handCheckHoldSeconds` / `handLostGuideDelay` | 0.4 / 1.0초 |
| 시간 | `keywordIdleTimeoutSeconds` / `drawingIdleTimeoutSeconds` | 45 / 90초 |
| 시간 | `resultSeconds` / `cardSeconds` | 14 / 20초 |
| 시간 | `endCooldownSeconds` / `aiMinWaitSeconds` | 5 / 3초 |
| 별 구역 | `posture` | Standing (다른 선택지: Seated, Custom) |
| 별 구역 | `standingZone` (고도, 좌우, 거리) | +8°~+55°, ±90°, 0.45 m |
| 별 구역 | `seatedZone` (고도, 좌우, 거리) | +8°~+50°, ±90°, 0.40 m |
| 별 구역 | `ridgeMaxElevation`, `starRidgeMargin` | 6°, 2° |
| 별 구역 | `starRows`, `starJitter` | 4줄, 0.35 |
| 배치 | `guideElevation`, `guideTextSize`, `resultStorySize` | -27°, 0.075 m, 0.095 m |
| 하늘 | `enableStarDome`, `backgroundStarCount`, `backgroundStarBrightness` | 켬, 3200, 1.0 |
| 하늘 | `enableMilkyWay`, `milkyWayStrength` | 켬, 1.0 |
| 하늘 | `enableRidgeLayers`, `ridgeMaxElevation` | 켬, 8° |
| 하늘 | `enableLake`, `lakeShoreElevation` | 켬, -25° |
| 하늘 | `skyVignette`, `skyExposure` | 0.35, 1.0 |
| 하늘 | `enableShootingStars`, `shootingStarInterval` | 켬, 20~45초 |
| 이야기 | `storyTone` | Folk (다른 선택지: FairyTale, Poetic, Random) |
| 마지막 화면 | `showQrInHeadset`, `cardSeconds` | 끔, 18초(하늘에 올리기가 끝난 뒤부터) |
| 무인 전시 | `enableSkyAscend`, `ascendSeconds`, `ascendWaitMaxSeconds` | 켬, 4초, 9초 |
| 무인 전시 | `findAddress`, `findAddressSpoken`, `narrateFindAddress` | `constellation-vr.pages.dev`, 읽는 법, 켬 |
| 무인 전시 | `headsetOffResetSeconds`, `warnControllers` | 10초, 켬 |
| 실제 밤하늘 | `enableRealSky`, `realSkyHour`, `realSkyForwardAzimuth` | 켬, 21시, 180°(정면이 남쪽) |
| 실제 밤하늘 | `realSkyLatitude`, `realSkyLongitude`, `realSkyFaintBoost` | 37.57, 126.98(서울), 0.25 |
| 자세 | `posture` | Seated(강의실 의자에서 하는 무인 전시 기준) |
| 안내 자막 | `guideFollowMode`, `guideGazeOffset`, `guideDeadzone` | LazyGaze, -14°(시선 아래), 15°(이만큼 벗어나야 따라옴) |
| 안내 자막 | `guideMaxElevation`, `guideDimWhileDrawing` | 45°, 0.45(별 잇는 동안 흐리게) |
| 안내 자막 | `guideCollapseBaseSeconds`, `guideReexpandIdleSeconds` | 4초(+글자당 0.08초) 뒤 작은 별로 접힘, 6초 멈추면 다시 펼침 |
| 안내 | `enableEdgeArrows`, `showGestureLabels` | 켬(시야 밖 화살표), 켬(시범 손 옆 "집기" 등) |
| 안내 | `enableVoicePrompts`, `voicePromptDelay` | 켬, 8초(막혔을 때 한 번 음성 안내. 처음 받은 음성은 헤드셋에 저장해 재사용) |
| 모두의 하늘 | `enableSharedSky`, `sharedSkyMaxCount`, `sharedSkyLabelCount` | 켬, 40, 12 |
| 모두의 하늘 | `sharedSkySize`, `sharedSkyBrightness` | 9°, 0.55 |
| 키워드별 하늘 | `enableKeywordSky`, `keywordSkyIntensity` | 켬, 1.0 |
| 연출 | `enableLineFlow`, `lineFlowStrength` | 켬, 0.6 |
| 연출 | `enableCompletionEffect`, `completionStepSeconds` | 켬, 0.18초 |
| 연출 | `enableCompletionRipple`, `enableWaterRipples`, `waterRippleInterval` | 켬, 켬, 2.5~6초: 호수 곳곳에서 저절로 물결이 인다 |
| 연출 | `waterRipplesFollowHands` | 끔: 켜면 손이 호수 쪽을 가리킬 때도 물결이 인다 |
| 성능 | `qualityTier` | Medium (Low / Medium / High) |
| 성능 | `usePostProcessing`, `ambientParticleCount` | 끔(High에서만 적용), 120 |
| 후처리 | `bloomIntensity`, `bloomThreshold`, `bloomScatter` | 0.9, 0.8, 0.65 |
| 후처리 | `bloomQuarterResolution`, `bloomIterations` | 켬, 3 |
| 후처리 | `vignetteIntensity`, `postContrast`, `postSaturation` | 0.15, 8, 6 |
| 후처리 | `postTonemapping`, `filmGrainIntensity` | 끔, 0 |
| 캡처 | `captureJpegQuality` | 80 |

중계 서버 쪽 값은 `worker/wrangler.toml`의 `[vars]`에 있다: `RATE_LIMIT_PER_MINUTE`(6), `CLAUDE_MODEL`, `CLAUDE_EFFORT`, `CARD_TTL_DAYS`.

프레임이 떨어지면 `qualityTier`를 Low로 낮춘다.

### 설정값이 바뀌지 않을 때

인스펙터에서 설정을 한 번이라도 고쳐 저장하면, 그때의 값이 모두 에셋에 적혀 코드의 기본값보다 우선한다. 그래서 코드가 기본값을 바꾸면 `ConstellationConfig`의 기본값 판(`defaultsVersion`)을 올리고, 에셋이 옛 판이면 바뀐 항목만 새 값으로 덮어쓴다. 에디터를 열 때 자동으로 저장되고, 빌드에서도 실행할 때 적용된다.

- 덮어쓰는 것은 그 판에서 기본값이 바뀐 항목뿐이다. 다른 항목에서 직접 고친 값은 그대로 남는다.
- 판이 올라간 뒤에 같은 항목을 인스펙터에서 다시 고치면 그 값이 유지된다.
- `defaultsVersion`은 직접 고치지 않는다. Low에서는 배경 별이 절반으로 줄고, 호수에 비친 별·별똥별·먼지 입자가 꺼진다. 그래도 모자라면 `enableLake`, `enableRidgeLayers`, `enableMilkyWay` 순서로 끈다.

### URP 후처리 켜 보기

기본 화면은 후처리 없이 그린다. 블룸을 시험하려면 `qualityTier`를 High로, `usePostProcessing`을 켠다. 둘 다 맞아야 적용된다.

- 켠 뒤 기기에서 72fps가 유지되는지 먼저 본다. 떨어지면 `bloomIterations`를 2로 낮추고, 그래도 안 되면 끈다.
- 톤매핑(`postTonemapping`)은 URP 에셋의 HDR이 켜져 있을 때만 의미가 있다. 지금은 HDR이 꺼져 있고, 켜면 비용이 더 든다.
- 필름 그레인은 VR에서 두 눈에 다른 잡음이 보여 거슬릴 수 있다. 0으로 두는 것을 권한다.

헤드셋 안에서 하늘이 너무 어둡거나 밝으면 `skyExposure`를, 별이 약하면 `backgroundStarBrightness`를 조정한다.

### 별 구역

잡는 별은 체험을 시작할 때(손 인식 직후)의 눈 위치와 정면을 기준으로 놓는다. 각도는 눈높이가 0°, 위가 +다.

- 상한은 45°에서 잘리고, 하한은 `ridgeMaxElevation + starRidgeMargin`(기본 10°) 아래로 내려가지 않는다. 그래서 별은 항상 능선보다 위에 보인다.
- 별이 눈높이보다 위에 있으므로 팔은 어깨보다 올라간다. 계산상 평균 45°, 가장 높은 별에서 60° 정도 올린다. 힘들어 보이면 `elevationMax`를 낮추거나 `distance`를 줄인다.
- 어린이는 팔이 짧다. `distance`를 0.35~0.40으로 줄여 확인한다.
- 구역을 좁히면 별 사이가 가까워져 옆 별이 잡히기 쉽다. 그럴 때는 `candidateStarCount`를 줄이거나 `starGrabRadius`를 줄인다.
- 머리를 많이 움직이면(숙이거나 앉으면) 가까운 별이 능선 쪽으로 내려와 보일 수 있다. 기준은 시작 순간의 눈 위치다.

### 소리

환경음은 단계에 따라 크기가 바뀐다. 대기 화면에서 가장 크고, 별을 잇는 동안 조금 줄고, 결과 화면에서 가장 작다. 풀벌레와 물소리는 체험 공간 주변에 고정되어 있어 고개를 돌리면 방향이 바뀐다.

- 풀벌레가 거슬리면 `cricketsVolume`을, 전체가 크면 `natureVolume`을 낮춘다.
- 합성음이 마음에 들지 않으면 이음매 없이 반복되는 녹음 파일을 `cricketsClip`, `windClip`, `waterClip`에 넣는다. 외부 파일을 쓰면 출처와 라이선스를 문서에 적는다.
- Unity 기본 공간음은 좌우와 거리만 표현한다. 위아래 방향감은 없다.

## 구현하면서 정한 것

명세에 없거나 미정이던 부분을 이렇게 정했다. 바꾸고 싶으면 해당 파일을 고친다.

| 항목 | 정한 내용 | 위치 |
| --- | --- | --- |
| 키워드별 하늘 | 키워드를 고르면 하늘이 달라진다. 소원은 유성우, 모험은 오로라, 소중한 사람은 반딧불. 명세에 없던 기능 | `KeywordSky.cs`, `ConstellationAurora.shader` |
| 모두의 하늘 | 카드를 올릴 때 별자리 모양을 함께 보내 서버 목록에 쌓고 번호를 매긴다. 앱은 `/sky`로 받아 먼 하늘에 그리고, 모니터는 `/wall` 페이지를 띄운다. 명세에 없던 기능 | `worker/src/sky.js`, `SharedSky.cs` |
| F-12 저장 방식 | Worker의 `/card`가 Cloudflare KV에 30일 보관. 카드는 휴대폰에서 열리는 웹 페이지 | `worker/src/card.js` |
| 캡처 방식 | 카메라 촬영 대신 별 좌표로 512px 그림을 직접 그림 | `CaptureService.cs` |
| 완성 방법 | 소원을 빌듯이 양손을 모으면 완성된다(F-07). '완성' 별은 기본으로 끔(`enableFinishButton`). 켜면 별을 3개 이상 이었을 때 별 구역 아래에 뜨고, 집어도 완성된다 | `FinishButton.cs` |
| 시범 손 | 한동안 입력이 없으면 반투명한 시범 손이 핀치, 끌어서 잇기, 왼손 취소, 소원을 빌듯 손바닥을 마주 모으는 동작을 보여 준다 | `GestureGuide.cs` |
| 잡기 보조 | 연달아 빗나가면 잡기 반경을 한 번에 20%씩(최대 60%) 넓히고, 별을 잡으면 원래대로 돌린다 | `ConstellationDrawer.cs` |
| 되돌리기 | 명세대로 선이 없으면(별 1개) 아무 일도 없음. 첫 별은 바꿀 수 없다 | `ConstellationDrawer.cs` |
| 무입력 복귀 | KeywordSelect뿐 아니라 Drawing에도 적용 | `SessionController.cs` |
| 다음 체험 시작 | 끝난 뒤 5초 쉬고, 손을 한 번 내렸다가 들어야 시작 | `SessionController.cs` |
| 손 표시 | 손 모델 대신 손끝·손바닥에 빛나는 점 | `HandVisual.cs` |
| 한글 폰트 | Gowun Dodum(OFL)을 `Assets/Resources/Fonts`에 포함 | `TextFactory.cs` |
| 금칙어 | 프롬프트 금지에 더해 뜻이 분명한 낱말 목록으로 한 번 더 거름 | `worker/src/rules.js`, `StoryRules.cs` |
| 호출 제한 | Worker 인스턴스 메모리 기준이라 엄밀하지 않음. 지출 상한은 Anthropic 콘솔 한도로 건다 | `worker/src/rateLimit.js` |

이름·이야기 규칙은 Worker와 앱 두 곳에 있다. 한쪽을 바꾸면 다른 쪽도 맞춘다.

## 스크린샷과 성능 확인 도구

- **자동 스크린샷**: 메뉴 **Constellation > 스크린샷 찍기 (자동 플레이)** 를 누르면 Main 씬이 플레이되고, 가짜 손이 체험을 한 바퀴 돌리며 단계마다 Game 뷰를 저장한다. 약 40초 걸리고 끝나면 플레이가 멈춘다. 결과는 프로젝트 폴더의 `Screenshots/`에 `01_idle.png`부터 차례로 생긴다(**Constellation > 스크린샷 폴더 열기**). 이 폴더는 커밋되지 않는다.
  - 해상도는 Game 뷰 크기를 따른다. 브로셔용은 Game 뷰를 3840×2160으로 맞추고 실행한다.
  - 촬영 중에는 마우스와 키보드 입력이 무시된다. Game 뷰를 가리거나 닫지 않는다.
  - 서버가 연결되어 있지 않으면 결과는 폴백 이야기로 찍히고 카드 화면은 건너뛴다.
- **FPS 표시**: 아래 "72fps 확인하는 법"을 본다.

### 72fps 확인하는 법

**방법 1: 앱 안의 FPS 표시 (가장 간단)**

1. `Assets/Resources/ConstellationConfig.asset`에서 `showFpsOverlay`를 켠다.
2. 평소처럼 Quest로 빌드해 실행한다(개발 빌드가 아니어도 된다).
3. 시야 아래쪽에 두 줄이 뜬다.
   - 첫 줄: `72 fps  평균 13.9 ms  최악 15.2 ms` (0.5초마다 갱신)
   - 둘째 줄: `느린 프레임 0.4% (12 / 3000)` (켠 뒤부터 누적, 72fps를 못 지킨 프레임의 비율)
4. 체험을 처음부터 끝까지 두세 번 돈다. 특히 별이 나타날 때, 완성 연출, 결과 화면, 오로라(모험 키워드)를 본다.
5. 판단 기준: 첫 줄이 대부분 72 근처이고, 둘째 줄의 느린 프레임이 1% 아래면 괜찮다. 5%를 넘거나 첫 줄이 60 아래로 자주 떨어지면 `qualityTier`를 Low로 낮추고 다시 본다.
6. **전시 빌드를 만들기 전에 반드시 `showFpsOverlay`를 끈다.**

Quest는 화면을 초당 72번 그리므로 표시는 72를 넘지 않는다.

**방법 2: OVR Metrics Tool (Meta 공식 도구)**

앱을 다시 빌드하지 않고 어떤 앱에서나 프레임을 볼 수 있다. Meta Horizon Store(또는 Meta Quest Developer Hub)에서 OVR Metrics Tool을 설치하고, 실행해서 오버레이를 켠 뒤 Constellation을 실행하면 시야에 FPS와 GPU·CPU 사용률이 뜬다. 메뉴 이름은 버전에 따라 다를 수 있다.

## 실기기에서만 확인할 수 있는 것

에디터나 계산으로는 알 수 없어 Quest 3에서 직접 봐야 하는 항목이다.

### 프레임

- [ ] 대기, 키워드, 별 잇기, 완성, 결과, 카드 각 단계에서 72fps가 유지된다(FPS 표시 또는 OVR Metrics Tool).
- [ ] 완성 연출과 결과로 넘어가는 순간에 끊기지 않는다.
- [ ] 앱을 켠 직후(은하수와 소리를 만드는 동안) 화면이 멈추지 않는다.
- [ ] 모자라면 `qualityTier`를 Low로 낮췄을 때 얼마나 나아지는지 본다.
- [ ] (선택) High + `usePostProcessing`을 켰을 때도 72fps가 나오는지 본다.

### 밝기와 화면

- [ ] 별자리가 새겨지는 순간 주변 별들이 바깥으로 차례로 반짝이며 사라지고, 배경 별이 잠깐 밝아진다.
- [ ] 호수 곳곳에서 몇 초마다 저절로 물결이 일고, 먼 곳의 물결은 납작하게 보인다. 어지럽지 않다(`waterRippleInterval`).

- [ ] 키워드 세 개를 각각 골랐을 때 유성우, 오로라, 반딧불이 보이고 별 잇기를 방해하지 않는다(`keywordSkyIntensity`).
- [ ] 오로라가 잡는 별 뒤에서 너무 밝아 별이 묻히지 않는다.

- [ ] 위쪽과 뒤쪽 하늘에 다른 사람들의 별자리가 작게 보이고, 잡는 별과 헷갈리지 않는다(`sharedSkyBrightness`).
- [ ] 이름표가 읽히되 눈에 거슬리지 않는다(`sharedSkyLabelCount`).
- [ ] 체험을 마치고 대기 화면으로 돌아오면 방금 만든 별자리가 하늘에 더해져 있다.

- [ ] 헤드셋 안에서 하늘이 너무 어둡거나 밝지 않다(`skyExposure`).
- [ ] 은하수가 보인다(`milkyWayStrength`). 배경 별이 충분히 보인다(`backgroundStarBrightness`).
- [ ] 작은 배경 별이 머리를 움직일 때 깜빡이지 않는다.
- [ ] 잡는 별이 배경 별과 확실히 구분된다.
- [ ] 호수 잔물결이 어지럽지 않다. 거슬리면 `enableLake`를 끈다.
- [ ] 안내 글자와 결과 이야기가 배경 위에서 잘 읽힌다.
- [ ] 흐르는 선의 빛과 완성 순간의 번쩍임이 눈부시지 않다(`lineFlowStrength`).

### 손과 별 잡기

- [ ] 키워드 화면과 별 잇기 시작 때 1.5초쯤 지나면 시범 손이 핀치를 보여 주고, 직접 집으면 사라진다.
- [ ] 별 하나만 이은 채 3초 멈추면 옆 별로 끌어서 잇는 시범이 나온다.
- [ ] 별 두 개를 처음 이으면 왼손으로 살짝 집는(취소) 시범이 잠깐 나온다.
- [ ] 별 3개 이상에서 5초 동안 멈추면 소원을 빌듯 두 손을 모으는 시범과 안내가 나온다.
- [ ] 결과 화면에서 고르기 버튼이 낭독이 끝난 뒤에 나온다. 고르지 않고 있으면 '남기기'를 집는 시범이 나온다.
- [ ] 시범 손이 실제 손이나 별을 가려 방해되지 않는다.
- [ ] 맨 위 줄(55°) 별에도 팔이 편하게 닿는다. 힘들면 `standingZone`의 `elevationMax`를 낮춘다.
- [ ] 맨 아래 줄 별이 산 능선과 겹쳐 보이지 않는다(`ridgeMaxElevation`).
- [ ] 일부러 두 번 빗나가면 힌트 문구가 뜨고, 그다음에는 조금 더 쉽게 잡힌다.

- [ ] 손가락과 손바닥이 손처럼 읽히고, 엄지와 검지가 구분된다.
- [ ] 실제 손 추적에서 손가락 선이 심하게 떨리지 않는다.
- [ ] 손이 별을 가려 방해되지 않는다(`handPalmOpacity`, `handFingerWidth`).
- [ ] 두 손끝이 가까워질 때 빛이 모이는 타이밍이 실제 핀치와 맞는다(`pinchHintRange`, `pinchStartDistance`).
- [ ] 별에 고리가 뜬 상태에서 핀치하면 그 별이 잡힌다. 옆 별이 잡히는 일이 드물다(`starGrabRadius`).
- [ ] 성인과 어린이 모두 모든 별에 손이 닿는다(`standingZone`의 `distance`, `elevationMax`).
- [ ] 팔을 올리는 높이가 힘들지 않다. 힘들면 `elevationMax`를 낮춘다.
- [ ] 앉아서 운영한다면 `posture`를 Seated로 바꿔 같은 항목을 본다.
- [ ] 능선과 잡는 별이 겹쳐 보이지 않는다.

### 소리

- [ ] 헤드셋 스피커에서 풀벌레 고음이 거슬리지 않는다(`cricketsVolume`).
- [ ] 환경음, 화음 배경, 효과음의 크기 균형이 맞다(`natureVolume`, `ambientVolume`, `effectVolume`).
- [ ] 고개를 돌리면 풀벌레와 물소리의 방향이 바뀐다.
- [ ] 핀치 틱 소리가 너무 크거나 작지 않다(`pinchVolume`).
- [ ] 완성 순간의 종소리와 화음이 겹쳐 시끄럽지 않다.
- [ ] 전시장 소음 속에서도 들린다.

## 진짜 별자리 모드

손을 들면 두 아이콘 중 하나를 고른다. ⭐ 나만의 별자리(지금까지의 흐름)와 🔭 진짜 별자리다.

1. **고르기**: 오늘 저녁 고도 25° 위에 떠 있는 별자리 중 3개. 최근에 나온 9개는 피한다(헤드셋에 기억). 아이콘은 그 별자리 모양, 아래에 이름과 "삼태성 · 동쪽 하늘" 같은 설명.
2. **따라 잇기**: 오늘 밤 하늘에서 보이는 기울기 그대로 별자리를 별 구역에 크게 띄우고, 헷갈리게 하는 별 6개를 섞는다. 다음에 집을 별이 깜빡이고 마지막으로 이은 별에서 흐린 안내 선이 이어진다. 다른 별을 집으면 "깜빡이는 별을 집어 보세요". 이미 이은 별로 되돌아가는 걸음도 있다(한 붓 그리기가 안 되는 모양).
3. **제자리로**: 완성 연출 뒤 별자리가 오늘 밤 하늘의 실제 자리로 날아가 은빛 선과 이름표로 빛난다. "오리온자리는 오늘 밤 동쪽 하늘에 있어요". 시야 밖이면 화살표가 가리킨다.
4. **옛이야기**: 이름과 이야기를 띄우고 읽어 준다. 미리 쓴 이야기라 AI를 부르지 않는다. 처음 읽은 음성은 헤드셋에 저장해 다음부터 바로 읽는다.
5. **마지막**: "오리온자리를 찾은 37번째 사람이에요"와 찾기 주소. [나만의 별자리 만들기]를 집으면 키워드 고르기로 이어지고, [마치기]나 15초 동안 고르지 않으면 대기 화면으로.

- **은빛 도감**: 누군가 한 번이라도 찾은 별자리는 대기 화면 하늘에 은은한 은빛 선으로 남는다(서버 `/real/found`).
- 별자리 데이터와 이야기: `tools/real_constellations_ko.json`을 고친 뒤 `python3 tools/build_real_sky.py <d3-celestial data 폴더>`로 다시 만든다. 앱용(`Assets/Resources/Data/`)과 서버용(`worker/src/real_constellations.json`)이 함께 바뀐다.
- 설정값: `enableRealMode`, `realMinAltitude`(25°), `realChoiceCount`(3), `realDistractors`(6), `realFigureWidth`(70°), `realLookSeconds`(4초), `realEndSeconds`(15초), `showFoundFigures`, `foundFigureBrightness`, `realFigureColor`.

## 모두의 하늘과 내 별자리 찾기 (무인 장기 전시)

전시는 강의실에 헤드셋만 두는 무인 장기 전시다. 모니터도 QR 안내판도 없고, 헤드셋에는 다른 게임도 함께 깔린다. 체험자가 앱 목록에서 Constellation을 직접 켠다.

방문자들이 만든 별자리가 서버에 쌓이고, 앱은 대기 화면으로 돌아올 때마다 목록을 받아 먼 하늘에 작게 그린다. 카드에는 "몇 번째 별자리" 번호가 붙는다.

- **하늘에 올리기**: '남기기'를 고르면 이은 별자리가 금빛 그대로 작아지며 모두의 하늘 제자리로 날아간다(4초). 하늘 전체가 돌아 그 자리가 체험자가 바라보던 쪽 높은 하늘에 온다. 다음 체험자는 대기 화면에서 그 별자리를 본다.
- **마지막 화면**: 그림·번호·이름과 "휴대폰에서 **constellation-vr.pages.dev** 에 들어가 '이름'을 찾아보세요"를 18초 동안 보여 주고 한 번 읽어 준다. 서버에 올라가지 못했으면 "이 하늘에만 남았어요"라고만 알린다.
- **내 별자리 찾기**: `https://constellation-vr.pages.dev/`(Worker의 `GET /`)에서 이름 일부나 번호로 찾고, 누르면 카드 페이지가 열린다. 검색어가 없으면 최근 15개가 나온다. 보관 목록은 최근 1000개, 카드는 365일 보관한다.
- **짧은 주소**: `pages/_worker.js`가 Cloudflare Pages 프로젝트 `constellation-vr`로 배포되어 찾기 페이지와 카드 페이지만 Worker로 넘긴다. 배포는 저장소 최상위에서 `npx wrangler pages project create constellation-vr --production-branch main`(처음 한 번), `npx wrangler pages deploy pages --project-name constellation-vr --branch main`. 이름을 바꾸면 Config의 `findAddress`, `findAddressSpoken`도 바꾼다.
- **헤드셋을 벗으면**: 10초가 지나면(또는 앱이 그만큼 멈췄다 돌아오면) 진행 중인 체험을 버리고 대기 화면으로 돌아간다.
- **컨트롤러를 들고 있으면**: 손 대신 컨트롤러가 잡히면 "컨트롤러를 내려놓고 두 손을 눈앞으로 들어 보세요"를 띄운다. Quest 설정의 손 추적 자동 전환이 켜져 있어야 한다.
- **실제 밤하늘**: 배경 별은 오늘 날짜 저녁 9시 서울 하늘의 실제 별(6등급까지, 지평선 위 약 2,500개)이고, 은하수도 실제 은하면 방향에 놓인다. 앱을 켤 때 한 번 계산하므로 장기 전시 동안 계절에 따라 하늘이 바뀐다. 정면(+Z)이 남쪽이 되게 돌려 둔다(강의실의 실제 방위와는 맞추지 않는다). 별 데이터를 다시 만들려면 d3-celestial의 `data` 폴더를 받아 `python3 tools/build_real_sky.py <data 폴더>`.
- **안내 위치**: 체험자는 별을 잇느라 위를 본다. 그래서 안내 자막은 보고 있는 곳에서 14° 아래에 두고, 시선이 15° 넘게 벗어날 때만 따라온다. 별을 잇는 동안에는 흐려지고, 오래 떠 있으면 작은 별로 접혔다가 6초 동안 멈춰 있으면 다시 펼쳐진다. 봐야 할 것(키워드 아이콘, 남기기 버튼, 날아가는 별자리, 마지막 화면)이 시야 밖에 있으면 시야 가장자리에 화살표가 뜬다. 같은 단계에서 8초 동안 아무것도 안 하면 짧은 음성 안내가 한 번 나온다. 마지막 화면은 별자리가 도착했을 때 보고 있던 쪽에 뜬다.
- **앱 아이콘**: `Assets/Art/AppIcon.png`(브로셔에서 자른 그림). 프로젝트를 열면 설정 메뉴가 기본 아이콘으로 넣는다(이미 아이콘이 있으면 그대로 둔다).
- 중계 서버에 KV가 연결되어 있어야 한다([worker/README.md](../worker/README.md)). 서버가 없으면 이번 실행에서 만든 별자리만 하늘에 남는다.
- `/wall`(모니터용 페이지)은 그대로 남아 있지만 이번 전시에서는 쓰지 않는다.
- 전시 전에 시험으로 만든 별자리를 지우려면 KV에서 `sky:index` 키를 지운다(명령은 worker/README.md).

## 전시 당일 확인

- [ ] 전시장 와이파이로 AI 결과가 10초 안에 오는지 확인한다. 안 되면 휴대폰 핫스팟으로 바꾼다.
- [ ] 와이파이를 끄고도 폴백 이야기로 끝까지 가는지 확인한다.
- [ ] 휴대폰으로 `constellation-vr.pages.dev`에 들어가 방금 만든 별자리를 이름으로 찾고 카드가 열리는지 확인한다.
- [ ] 체험 중에 헤드셋을 벗고 10초 뒤 다시 쓰면 대기 화면부터 시작한다.
- [ ] 컨트롤러를 든 채로 앱을 켜면 내려놓으라는 안내가 나온다.
- [ ] 앱 목록에서 Constellation 아이콘이 보인다.
- [ ] 전시장 조명에서 손 추적이 되는지 확인한다.
