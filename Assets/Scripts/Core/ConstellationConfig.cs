using System;
using UnityEngine;

namespace Constellation
{
    /// <summary>키워드 하나. 서버로 보내는 값(id)과 화면 문구(label)를 분리해 둔다.</summary>
    [Serializable]
    public class KeywordDefinition
    {
        [Tooltip("서버로 보내는 값. wish, adventure, loved_one 중 하나")]
        public string id;
        [Tooltip("아이콘 아래에 보이는 짧은 문구")]
        public string label;
        [Tooltip("선택 직후 안내에 쓰는 긴 문구")]
        public string description;
        public Color color = Color.white;
    }

    /// <summary>되돌리기 제스처 종류(명세: 미정, 테스트 후 결정).</summary>
    public enum UndoGestureType
    {
        /// <summary>손바닥을 펴고 옆으로 빠르게 쓸기</summary>
        PalmSwipe,
        /// <summary>엄지와 중지를 맞대기</summary>
        MiddlePinch,
        /// <summary>오른손으로 잇고 왼손으로 취소. 왼손 핀치를 짧게 하면 마지막 선, 길게 쥐면 전부 지운다</summary>
        LeftPinch,
        /// <summary>양손으로 잇는다. 오른손 주먹을 쥐었다 펴면 마지막 별, 계속 쥐고 있으면 전부 지운다. 왼손 주먹을 쥐고 있으면 이전 단계로 돌아간다</summary>
        Fist
    }

    /// <summary>품질 단계. 기기에서 프레임이 떨어지면 낮춘다.</summary>
    public enum QualityTier
    {
        /// <summary>가장 가볍다. 먼지 입자와 후처리를 끈다.</summary>
        Low,
        /// <summary>기본. 추가 화면 패스 없이 셰이더만으로 그린다.</summary>
        Medium,
        /// <summary>URP 후처리(Bloom 등)를 허용한다. 기기에서 72fps를 확인한 뒤에만 쓴다.</summary>
        High
    }

    /// <summary>AI가 지어 주는 이야기의 말투.</summary>
    public enum StoryTone
    {
        /// <summary>옛이야기(민담풍). "~했대요"</summary>
        Folk,
        /// <summary>동화풍. "~했어요"</summary>
        FairyTale,
        /// <summary>시적인 문장</summary>
        Poetic,
        /// <summary>체험마다 셋 중 하나를 무작위로</summary>
        Random
    }

    /// <summary>체험 자세. 잡는 별의 높이와 거리가 달라진다.</summary>
    /// <summary>안내 글자가 따라오는 방식</summary>
    public enum GuideFollowMode
    {
        /// <summary>보고 있는 곳에서 조금 아래. 크게 벗어날 때만 따라온다(기본)</summary>
        LazyGaze,
        /// <summary>예전 방식: 좌우만 따라오고 높이는 고정</summary>
        Horizon
    }

    public enum PlayPosture
    {
        Standing,
        Seated,
        Custom
    }

    /// <summary>잡는 별을 놓는 구역. 각도는 체험 시작 때의 눈높이와 정면을 기준으로 한다.</summary>
    [Serializable]
    public class StarZonePreset
    {
        [Tooltip("아래쪽 한계(도). 눈높이가 0, 위가 +")]
        public float elevationMin = 10f;
        [Tooltip("위쪽 한계(도). 55도를 넘으면 55도로 자른다")]
        public float elevationMax = 35f;
        [Tooltip("좌우로 퍼지는 각도의 절반(도)")]
        public float azimuthHalfRange = 55f;
        [Tooltip("눈에서 별까지의 거리(m). 손이 닿아야 한다")]
        public float distance = 0.45f;
    }

    /// <summary>
    /// 모든 수치와 문구를 모아 둔 설정 파일(docs/spec.md "설정값").
    /// Assets/Resources/ConstellationConfig.asset 을 인스펙터에서 고치면 된다.
    /// "기기 테스트 후 조정"이라고 적힌 값은 Quest 3 실기기에서 맞춘다.
    /// </summary>
    [CreateAssetMenu(fileName = "ConstellationConfig", menuName = "Constellation/Config")]
    public class ConstellationConfig : ScriptableObject
    {
        public const string ResourcePath = "ConstellationConfig";

        static ConstellationConfig s_Instance;

        /// <summary>Resources에서 설정을 읽는다. 에셋이 없으면 기본값으로 만든다.</summary>
        public static ConstellationConfig Load()
        {
            if (s_Instance != null)
                return s_Instance;
            s_Instance = Resources.Load<ConstellationConfig>(ResourcePath);
            if (s_Instance == null)
            {
                Debug.LogWarning("[Constellation] Resources/ConstellationConfig.asset 이 없어 기본값을 씁니다.");
                s_Instance = CreateInstance<ConstellationConfig>();
            }
            s_Instance.ApplyDefaultUpdates();
            return s_Instance;
        }

        // ------------------------------------------------------------------ 기본값 갱신
        //
        // 인스펙터에서 설정을 한 번이라도 고쳐 저장하면, Unity는 그때의 값을 모두 에셋에 적어 둔다.
        // 그 뒤로는 코드의 기본값을 바꿔도 에셋에 적힌 옛 값이 이겨서 바뀐 내용이 반영되지 않는다.
        // 그래서 기본값을 바꾼 항목은 판(version)을 올리고, 에셋이 옛 판이면 그 항목만 새 값으로 덮어쓴다.
        // 덮어쓴 뒤에는 판 번호를 올려 두므로, 그다음에 인스펙터에서 고친 값은 그대로 유지된다.
        // 기본값을 또 바꾸면 CurrentDefaultsVersion을 올리고 아래에 단계를 하나 더한다.

        public const int CurrentDefaultsVersion = 7;

        [Header("기본값 판 (손대지 않는다)")]
        [Tooltip("코드가 기본값을 바꾼 항목을 에셋에 반영했는지 기억하는 번호. 직접 고치지 않는다")]
        [SerializeField] int defaultsVersion = 0;

        /// <summary>에셋이 옛 판이면 그 뒤에 바뀐 기본값을 덮어쓴다. 바꾼 것이 있으면 true.</summary>
        public bool ApplyDefaultUpdates()
        {
            if (defaultsVersion >= CurrentDefaultsVersion)
                return false;
            int from = defaultsVersion;

            if (defaultsVersion < 2)
            {
                // 2판: 별 구역 7줄 63개(+8°~+55°), 이을 수 있는 별 12개, '완성' 별 대신 소원을 빌듯 두 손 모으기
                candidateStarCount = 63;
                maxStars = 12;
                starRows = 7;
                ridgeMaxElevation = 6f;
                standingZone = new StarZonePreset { elevationMin = 8f, elevationMax = 55f, azimuthHalfRange = 90f, distance = 0.45f };
                seatedZone = new StarZonePreset { elevationMin = 8f, elevationMax = 50f, azimuthHalfRange = 90f, distance = 0.40f };
                enableFinishButton = false;
                finishGuideDelaySeconds = 5f;
                msgDrawingHintCanFinish = "소원을 빌듯이 두 손을 모으거나 아래의 '완성' 별을 집으면 완성돼요";
                msgDrawingHintHandsOnly = "소원을 빌듯이 두 손을 모으면 별자리가 완성돼요";
                msgTooManyStars = "별은 {0}개까지 이을 수 있어요. 소원을 빌듯이 두 손을 모아 완성해 보세요";
            }

            if (defaultsVersion < 3)
            {
                // 3판: 무인 장기 전시. 앉아서 하는 배치, 카드 대신 하늘에 올리기와 '내 별자리 찾기' 주소 안내
                posture = PlayPosture.Seated;
                cardSeconds = 18f;
                msgChoiceHintConfirmOnly = "'남기기'를 집으면 별자리가 모두의 하늘에 올라가요";
                msgCardReady = "휴대폰에서 아래 주소로 들어가 별자리 이름을 찾아보세요";
            }

            if (defaultsVersion < 4)
            {
                // 4판: 안내를 시선 근처로(따라오는 자막), 실제 밤하늘, 진짜 별자리 모드
                guideFollowMode = GuideFollowMode.LazyGaze;
                guideFollowSpeed = 3f;
                guideDistance = 1.5f;
                guideTextSize = 0.06f;
                msgIdle = "손을 눈앞으로 들어 보세요";
            }

            if (defaultsVersion < 5)
            {
                // 5판: 현장 점검. 정면을 동쪽으로(겨울밤 은하수가 정면 지평선에서 떠오른다), 찾기 주소를 한 줄에 따로
                realSkyForwardAzimuth = 90f;
                msgFindCard = k_FindCardV5;
                msgRealFindCard = k_RealFindCardV5;
                msgModeOwn = k_ModeOwnV5;
                msgModeReal = k_ModeRealV5;
                msgRealQuestion = k_RealQuestionV5;
            }

            if (defaultsVersion < 6)
            {
                // 6판: 현장 테스트. 양손으로 잇고 주먹으로 지우기·돌아가기, 다시 만들기 횟수 제한 없음
                undoGesture = UndoGestureType.Fist;
                clearHoldSeconds = 1.5f;
                maxRedoCount = 0;
                msgChoiceHint = k_ChoiceHintV6;
                endCooldownSeconds = 2.5f;
            }

            if (defaultsVersion < 7)
            {
                // 7판: 처음 하는 사람 시점 점검. 주먹은 꽉 쥐어야 인식, 주먹 안내를 한 줄로
                fistUndoMinSeconds = 0.35f;
                msgUndoHintFist = k_UndoHintFistV7;
                msgBackHint = k_BackHintV7;
            }

            defaultsVersion = CurrentDefaultsVersion;
            Debug.Log("[Constellation] 설정 기본값을 " + from + "판에서 " + CurrentDefaultsVersion + "판으로 갱신했습니다.");
            return true;
        }

        // ------------------------------------------------------------------ 품질

        [Header("품질 (기기 성능 테스트 후 조정)")]
        [Tooltip("Low: 가장 가벼움 / Medium: 기본 / High: URP 후처리 허용")]
        public QualityTier qualityTier = QualityTier.Medium;

        [Header("하늘과 지형 (효과별 켜고 끄기)")]
        [Tooltip("배경 별을 메시로 그린다. 끄면 배경 별이 없다")]
        public bool enableStarDome = true;
        [Tooltip("배경 별 개수. 품질 단계가 Low면 절반만 쓴다")]
        public int backgroundStarCount = 3200;
        [Tooltip("배경 별 밝기")]
        [Range(0f, 3f)] public float backgroundStarBrightness = 1f;
        [Tooltip("은하수를 그린다")]
        public bool enableMilkyWay = true;
        [Tooltip("은하수 밝기")]
        [Range(0f, 3f)] public float milkyWayStrength = 1f;
        [Tooltip("능선을 세 겹으로 그린다. 끄면 가까운 언덕 한 겹만 그린다")]
        public bool enableRidgeLayers = true;
        [Tooltip("지평선 아래에 호수와 반사를 그린다. 끄면 어두운 땅만 그린다")]
        public bool enableLake = true;
        [Tooltip("호수가 끝나고 발밑의 땅이 시작되는 각도(도, 음수). 안내 글자가 물 위에 오게 하려면 더 낮춘다")]
        public float lakeShoreElevation = -25f;
        [Tooltip("시선 가장자리를 어둡게 하는 정도(하늘 셰이더 안에서 처리, 추가 비용 없음)")]
        [Range(0f, 1f)] public float skyVignette = 0.35f;
        [Tooltip("하늘 전체 밝기. 헤드셋에서 어둡거나 밝으면 조정한다")]
        [Range(0.3f, 3f)] public float skyExposure = 1f;
        [Tooltip("이은 선을 따라 빛이 흐르고, 새 선이 이어질 때 빛이 지나간다")]
        public bool enableLineFlow = true;
        [Tooltip("선을 따라 흐르는 빛의 세기")]
        [Range(0f, 2f)] public float lineFlowStrength = 0.6f;
        [Tooltip("완성 순간 별이 차례로 번쩍이고 빛이 선을 훑은 뒤 별자리가 새겨지는 연출")]
        public bool enableCompletionEffect = true;
        [Tooltip("별자리가 새겨지는 순간 빛이 퍼져 주변 별과 배경 별이 반응한다")]
        public bool enableCompletionRipple = true;
        [Tooltip("호수 곳곳에서 저절로 물결이 인다(물고기가 튀거나 이슬이 떨어진 것처럼)")]
        public bool enableWaterRipples = true;
        [Tooltip("저절로 이는 물결 사이의 간격(초, 최소~최대)")]
        public Vector2 waterRippleInterval = new Vector2(2.5f, 6f);
        [Tooltip("손이 호수 쪽(지평선 아래)을 가리킬 때도 물결을 일으킨다")]
        public bool waterRipplesFollowHands = false;
        [Tooltip("완성 연출에서 별 하나에서 다음 별로 넘어가는 시간(초)")]
        public float completionStepSeconds = 0.18f;
        [Tooltip("헤드셋 안의 카드 화면에 QR을 띄운다. 기본은 끔: 무인 전시에서는 휴대폰으로 헤드셋 속 QR을 찍을 수 없다")]
        public bool showQrInHeadset = false;
        [Tooltip("결과 화면에서 '남기기/다시 만들기'를 고르게 한다. 다시 만들면 서버(카드·모두의 하늘)에 올리지 않는다")]
        public bool enableRedoChoice = true;
        [Tooltip("한 체험에서 다시 만들 수 있는 횟수. 넘으면 '남기기'만 보인다. 0이면 제한 없이 다시 만들 수 있다")]
        public int maxRedoCount = 0;
        [Tooltip("고르지 않고 이 시간(초)이 지나면 '남기기'로 처리한다")]
        public float choiceTimeoutSeconds = 20f;
        [Tooltip("낭독이 끝나기를 기다리는 최대 시간(초). 넘으면 낭독 중이어도 고르기 버튼을 띄운다")]
        public float choiceWaitForNarrationSeconds = 30f;
        [Tooltip("두 버튼 사이의 거리(m)")]
        public float choiceButtonSpacing = 0.18f;
        [Tooltip("고르기 버튼의 높이(도, 정면 0·아래는 음수). 결과 이름·이야기와 안내 자막을 가리지 않게 그 아래에 둔다")]
        public float choiceButtonElevation = -26f;
        [Tooltip("결과 이야기를 목소리로 읽어 준다(중계 서버의 /tts 사용). 실패하면 글자만 보인다")]
        public bool enableNarration = true;
        [Range(0f, 1f)]
        public float narrationVolume = 0.9f;
        [Tooltip("낭독 음성을 기다리는 최대 시간(초). 넘으면 이번에는 읽지 않는다")]
        public float narrationTimeoutSeconds = 8f;
        [Tooltip("모두의 하늘: 앞선 방문자들의 별자리를 먼 하늘에 그린다(중계 서버의 /sky 에서 받아 온다)")]
        public bool enableSharedSky = true;
        [Tooltip("하늘에 그리는 별자리의 최대 개수(최근 것부터)")]
        public int sharedSkyMaxCount = 40;
        [Tooltip("이름표를 붙이는 개수(가장 최근 것부터). 품질 단계가 Low면 붙이지 않는다")]
        public int sharedSkyLabelCount = 12;
        [Tooltip("하늘에서 별자리 하나가 차지하는 크기(도)")]
        public float sharedSkySize = 9f;
        [Tooltip("모두의 하늘 밝기. 잡는 별을 방해하지 않게 어둡게 둔다")]
        [Range(0f, 2f)] public float sharedSkyBrightness = 0.55f;
        [Tooltip("키워드마다 하늘이 달라진다(소원: 유성우, 모험: 오로라, 소중한 사람: 반딧불)")]
        public bool enableKeywordSky = true;
        [Tooltip("키워드별 하늘 효과의 세기")]
        [Range(0f, 2f)] public float keywordSkyIntensity = 1f;
        [Tooltip("가끔 별똥별이 지나간다")]
        public bool enableShootingStars = true;
        [Tooltip("별똥별 사이의 간격(초, 최소~최대)")]
        public Vector2 shootingStarInterval = new Vector2(20f, 45f);

        // ------------------------------------------------------------------ 확정값

        [Header("별 (확정)")]
        [Tooltip("하늘에 뿌리는 후보 별 개수")]
        public int candidateStarCount = 63;
        [Tooltip("완성에 필요한 최소 별 개수")]
        public int minStars = 3;
        [Tooltip("이을 수 있는 최대 별 개수")]
        public int maxStars = 12;

        [Header("키워드 (확정, 문구와 색은 조정 가능)")]
        public KeywordDefinition[] keywords =
        {
            new KeywordDefinition { id = "wish", label = "소원", description = "소원을 비는 별자리", color = new Color(1.00f, 0.85f, 0.45f) },
            new KeywordDefinition { id = "adventure", label = "모험", description = "모험을 떠나는 별자리", color = new Color(0.45f, 0.85f, 1.00f) },
            new KeywordDefinition { id = "loved_one", label = "소중한 사람", description = "소중한 사람을 위한 별자리", color = new Color(1.00f, 0.60f, 0.75f) },
        };

        [Header("AI 요청 (확정)")]
        [Tooltip("AI 응답을 기다리는 최대 시간(초)")]
        public float aiTimeoutSeconds = 10f;
        [Tooltip("AI 이야기의 말투. Random이면 체험마다 달라진다. 폴백 이야기는 항상 옛이야기 말투다")]
        public StoryTone storyTone = StoryTone.Folk;
        [Tooltip("응답이 빨리 와도 별빛 연출을 보여 주는 최소 시간(초). 기기 테스트 후 조정")]
        public float aiMinWaitSeconds = 3f;

        [Header("캡처 이미지 (확정, 품질은 테스트)")]
        [Tooltip("캡처 이미지 한 변 크기(px)")]
        public int captureSize = 512;
        [Tooltip("JPEG 품질(1~100). 기기 테스트 후 조정")]
        [Range(30, 100)] public int captureJpegQuality = 80;
        [Tooltip("앱이 보내는 이미지 크기 상한(바이트)")]
        public int captureMaxBytes = 200 * 1000;

        [Header("폴백 이야기 (확정)")]
        [Tooltip("Assets/Data/fallback_stories.json")]
        public TextAsset fallbackStoriesJson;

        // ------------------------------------------------------------------ 손 입력 (미정 → 초깃값)

        [Header("핀치 (기기 테스트 후 조정)")]
        [Tooltip("엄지·검지 끝 거리가 이보다 가까우면 핀치 시작(m)")]
        public float pinchStartDistance = 0.022f;
        [Tooltip("이보다 멀어지면 핀치 끝(m). 시작 값보다 커야 떨림이 없다")]
        public float pinchEndDistance = 0.04f;

        [Header("별 잡기 (기기 테스트 후 조정)")]
        [Tooltip("핀치 위치에서 이 거리 안의 별을 잡는다(m)")]
        public float starGrabRadius = 0.05f;
        [Tooltip("핀치한 채 끌어서 놓은 별로 잇는다(지나가는 별은 잇지 않는다)")]
        public bool selectWhileDragging = true;
        [Tooltip("끌어서 이을 때의 잡기 반경 비율(실수로 잡히는 것을 줄인다)")]
        [Range(0.2f, 1f)] public float dragGrabRadiusScale = 0.6f;
        [Tooltip("끌어서 이을 때 머리에서 본 방향이 이 각도(도) 안이면 별에 붙는다. 클수록 쉽게 이어진다")]
        [Range(1f, 12f)] public float dragSnapAngle = 5f;
        [Tooltip("끌어서 이을 때 손과 별의 거리(깊이) 차이가 이 값(m)을 넘으면 붙지 않는다")]
        [Range(0.05f, 0.6f)] public float dragSnapDepthTolerance = 0.3f;
        [Tooltip("키워드 아이콘 잡기 반경(m)")]
        public float keywordGrabRadius = 0.09f;

        [Header("처음 쓰는 사람 돕기 (기기 테스트 후 조정)")]
        [Tooltip("한동안 입력이 없으면 시범 손이 나타나 핀치와 양손 모으기를 보여 준다")]
        public bool enableGestureGuide = true;
        [Tooltip("처음 하는 동작은 이 시간(초)만 기다렸다가 바로 시범을 보여 준다. 한 번 해낸 동작은 아래 시간을 쓴다")]
        public float firstGuideDelaySeconds = 1.5f;
        [Tooltip("이 시간 동안 아무것도 집지 않으면 핀치 시범을 보여 준다(초)")]
        public float pinchGuideDelaySeconds = 5f;
        [Tooltip("별을 충분히 이은 뒤 이 시간 동안 완성하지 않으면 양손 모으기 시범을 보여 준다(초)")]
        public float finishGuideDelaySeconds = 5f;
        [Tooltip("연달아 이 횟수만큼 빗나가면 힌트 문구를 띄운다")]
        public int missHintCount = 2;
        [Tooltip("빗나갈 때마다 잡기 반경을 이 비율만큼 넓혀 준다(최대 3번, 별을 잡으면 원래대로). 0이면 끈다")]
        [Range(0f, 0.5f)] public float grabAssistPerMiss = 0.2f;
        [Tooltip("별을 충분히 이으면 '완성' 별을 띄운다. 집으면 양손 모으기 없이 완성된다(한 손 사용, 양손 인식 실패 대비)")]
        public bool enableFinishButton = false;
        [Tooltip("'완성' 별을 별 구역 아래로 얼마나 내려 둘지(도)")]
        public float finishButtonDrop = 9f;
        [Tooltip("'완성' 별의 잡기 반경(m)")]
        public float finishButtonRadius = 0.06f;
        [Tooltip("시범 손의 색")]
        public Color guideHandColor = new Color(0.85f, 0.85f, 1.0f);

        [Header("양손 모으기 (기기 테스트 후 조정)")]
        [Tooltip("두 손바닥 거리가 이보다 가까우면 모은 것으로 본다(m)")]
        public float handsTogetherDistance = 0.11f;
        [Tooltip("이보다 멀어져야 다시 인식한다(m)")]
        public float handsTogetherReleaseDistance = 0.2f;
        [Tooltip("모은 채 유지해야 하는 시간(초)")]
        public float handsTogetherHoldSeconds = 0.7f;

        [Header("되돌리기 제스처 (기기 테스트 후 조정)")]
        public UndoGestureType undoGesture = UndoGestureType.Fist;
        [Tooltip("LeftPinch: 왼손 핀치를, Fist: 오른손 주먹을 이 시간(초) 넘게 쥐고 있으면 이은 선을 모두 지운다")]
        public float clearHoldSeconds = 1.5f;
        [Tooltip("Fist: 오른손 주먹을 이 시간(초) 넘게 쥐었다 펴야 마지막 별을 지운다(손을 움직이다 잠깐 쥐어지는 것과 구분)")]
        public float fistUndoMinSeconds = 0.35f;
        [Tooltip("Fist: 왼손 주먹을 이 시간(초) 쥐고 있으면 이전 단계로 돌아간다(별 잇기 → 종류 고르기 등)")]
        public float backHoldSeconds = 1.0f;
        [Tooltip("손바닥 쓸기로 인정하는 최소 속도(m/s)")]
        public float undoSwipeSpeed = 1.0f;
        [Tooltip("손바닥 쓸기로 인정하는 최소 이동 거리(m)")]
        public float undoSwipeDistance = 0.22f;
        [Tooltip("되돌리기 뒤 다시 인식하기까지의 시간(초)")]
        public float undoCooldownSeconds = 1.0f;

        [Header("손 인식 (기기 테스트 후 조정)")]
        [Tooltip("손이 이 시간만큼 계속 보이면 시작한다(초). 명세: 1초 안에 넘어가야 한다")]
        public float handCheckHoldSeconds = 0.4f;
        [Tooltip("손이 이 시간만큼 안 보이면 손 인식 안내를 띄운다(초)")]
        public float handLostGuideDelay = 1.0f;
        [Tooltip("HandCheck에서 손이 계속 안 보이면 Idle로 돌아가는 시간(초)")]
        public float handCheckTimeoutSeconds = 15f;

        // ------------------------------------------------------------------ 시간 (미정 → 초깃값)

        [Header("상태별 시간 (기기 테스트 후 조정)")]
        [Tooltip("키워드 선택에서 무입력이면 Idle로 돌아가는 시간(초)")]
        public float keywordIdleTimeoutSeconds = 45f;
        [Tooltip("별 잇기에서 무입력이면 Idle로 돌아가는 시간(초)")]
        public float drawingIdleTimeoutSeconds = 90f;
        [Tooltip("Idle 복귀 몇 초 전에 무입력 안내를 띄울지(초)")]
        public float idleWarningLeadSeconds = 12f;
        [Tooltip("키워드 선택 효과를 보여 주는 시간(초)")]
        public float keywordSelectEffectSeconds = 0.9f;
        [Tooltip("결과 화면 유지 시간(초)")]
        public float resultSeconds = 14f;
        [Tooltip("마지막 화면(별자리 이름과 '내 별자리 찾기' 주소) 유지 시간(초). 하늘에 올리기가 끝난 뒤부터 센다")]
        public float cardSeconds = 18f;
        [Tooltip("카드 업로드를 기다리는 최대 시간(초)")]
        public float cardUploadTimeoutSeconds = 8f;
        [Tooltip("체험이 끝난 뒤 인사('함께해 주셔서 고마워요')를 보여 주는 시간(초). 이 뒤로는 손이 보이면 바로 다음 체험을 시작한다")]
        public float endCooldownSeconds = 2.5f;
        [Tooltip("일시 안내(별 부족, 별 초과 등)를 보여 주는 시간(초)")]
        public float alertSeconds = 3f;

        // ------------------------------------------------------------------ 배치 (기기 테스트 후 조정)

        [Header("별 구역 (기기 테스트 후 조정)")]
        [Tooltip("체험 자세. Standing/Seated는 아래 프리셋을, Custom은 customZone을 쓴다")]
        public PlayPosture posture = PlayPosture.Seated;
        [Tooltip("서서 하는 경우")]
        public StarZonePreset standingZone = new StarZonePreset { elevationMin = 8f, elevationMax = 55f, azimuthHalfRange = 90f, distance = 0.45f };
        [Tooltip("앉아서 하는 경우. 덜 뻗고 덜 올려도 닿게 한다")]
        public StarZonePreset seatedZone = new StarZonePreset { elevationMin = 8f, elevationMax = 50f, azimuthHalfRange = 90f, distance = 0.40f };
        [Tooltip("직접 정하는 경우")]
        public StarZonePreset customZone = new StarZonePreset();
        [Tooltip("능선(산 실루엣)의 최고 높이(도). 잡는 별은 이보다 위에만 놓는다")]
        public float ridgeMaxElevation = 6f;
        [Tooltip("능선과 잡는 별 사이에 두는 여유(도)")]
        public float starRidgeMargin = 2f;
        [Tooltip("별을 놓는 줄 수. 한 줄의 칸 수는 후보 별 개수에서 정해진다")]
        [Range(1, 9)] public int starRows = 7;
        [Tooltip("별과 별 사이의 최소 각도(도). 너무 붙어서 한 번에 여러 개가 잡히지 않게 한다")]
        [Range(0f, 20f)] public float starMinSeparation = 9f;
        [Tooltip("칸 안에서 별을 흔드는 정도(0이면 반듯한 격자, 클수록 불규칙). 크면 별끼리 가까워진다")]
        [Range(0f, 0.8f)] public float starJitter = 0.45f;
        [Tooltip("손이 이 거리 안으로 오면 별이 조금씩 커지기 시작한다(잡기 반경 바깥으로 더한 거리, m)")]
        public float starHintRange = 0.1f;
        [Tooltip("별 크기 범위(m)")]
        public Vector2 starSizeRange = new Vector2(0.028f, 0.05f);
        [Tooltip("이은 선의 굵기(m)")]
        public float lineWidth = 0.008f;

        [Header("키워드 아이콘 배치 (기기 테스트 후 조정)")]
        [Tooltip("머리에서 아이콘까지의 거리(m)")]
        public float keywordDistance = 0.45f;
        [Tooltip("아이콘 사이 간격(m)")]
        public float keywordSpacing = 0.2f;
        [Tooltip("아이콘 크기(m)")]
        public float keywordIconSize = 0.11f;
        [Tooltip("아이콘 높이를 머리보다 얼마나 낮출지(m)")]
        public float keywordDrop = 0.18f;

        [Header("안내 글자 (따라오는 자막)")]
        [Tooltip("LazyGaze: 보고 있는 곳에서 조금 아래, 크게 벗어날 때만 따라온다. Horizon: 예전 방식")]
        public GuideFollowMode guideFollowMode = GuideFollowMode.LazyGaze;
        [Tooltip("체험 중 안내를 시선에서 얼마나 아래에 둘지(도, 음수)")]
        public float guideGazeOffset = -14f;
        [Tooltip("대기 화면 제목과 안내를 시선에서 얼마나 아래에 둘지(도)")]
        public float guideGazeOffsetIdle = -6f;
        [Tooltip("시선이 이 각도(도)보다 많이 벗어나야 안내가 따라온다. 작게 둘러볼 때 흔들리지 않게 한다")]
        public float guideDeadzone = 15f;
        [Tooltip("안내가 올라갈 수 있는 최대 높이(도). 위를 아주 많이 볼 때 별을 가리지 않게")]
        public float guideMaxElevation = 45f;
        [Tooltip("안내가 내려갈 수 있는 최저 높이(도)")]
        public float guideMinElevation = -35f;
        [Tooltip("별을 잇는 동안 안내 글자의 밝기(0~1)")]
        [Range(0f, 1f)] public float guideDimWhileDrawing = 0.45f;
        [Tooltip("같은 안내가 이 시간(초) + 글자 수 × guideCollapsePerCharSeconds 동안 떠 있으면 작은 별로 접는다. 0이면 접지 않는다")]
        public float guideCollapseBaseSeconds = 4f;
        public float guideCollapsePerCharSeconds = 0.08f;
        [Tooltip("접힌 뒤 이 시간(초) 동안 아무것도 안 하면 다시 펼친다")]
        public float guideReexpandIdleSeconds = 6f;
        [Tooltip("봐야 할 것이 시야 밖에 있으면 시야 가장자리에 화살표를 띄운다")]
        public bool enableEdgeArrows = true;
        [Tooltip("시범 손 옆에 '집기' 같은 짧은 이름표를 붙인다")]
        public bool showGestureLabels = true;
        [Tooltip("같은 단계에서 이 시간(초) 동안 아무것도 안 하면 짧은 음성 안내를 한 번 들려준다")]
        public bool enableVoicePrompts = true;
        public float voicePromptDelay = 8f;

        [Header("글자 배치 (기기 테스트 후 조정)")]
        [Tooltip("안내 문구까지의 거리(m)")]
        public float guideDistance = 1.5f;
        [Tooltip("대기 화면에서 안내 문구의 높이 각도(도)")]
        public float guideElevationIdle = 2f;
        [Tooltip("체험 중 안내 문구의 높이 각도(도). 음수면 시선보다 아래. 별과 겹치지 않게 한다")]
        public float guideElevation = -27f;
        [Tooltip("안내 문구 글자 크기(m)")]
        public float guideTextSize = 0.06f;
        [Tooltip("안내 문구가 시선을 따라오는 빠르기")]
        public float guideFollowSpeed = 3f;
        [Tooltip("결과 글자까지의 거리(m)")]
        public float resultDistance = 2.5f;
        [Tooltip("별자리 이름 글자 크기(m)")]
        public float resultNameSize = 0.26f;
        [Tooltip("이야기 글자 크기(m). 길면 자동으로 줄어든다")]
        public float resultStorySize = 0.095f;
        [Tooltip("이야기 글상자 너비(m)")]
        public float resultStoryWidth = 2.1f;
        [Tooltip("결과 화면에서 별자리를 하늘로 올리는 각도(도)")]
        public float resultSkyPitch = 5f;
        [Tooltip("결과 화면에서 별자리를 멀리 보내는 배율(거리 = 별 구역 거리 × 배율)")]
        public float resultSkyScale = 5f;
        [Tooltip("카드 미리보기까지의 거리(m)")]
        public float cardDistance = 1.3f;

        // ------------------------------------------------------------------ 실제 밤하늘

        [Header("실제 밤하늘")]
        [Tooltip("배경 별을 실제 별(6등급까지)로 그린다. 오늘 날짜 저녁 하늘. 끄면 예전의 무작위 별")]
        public bool enableRealSky = true;
        [Tooltip("몇 시의 하늘을 보여 줄지(한국 시간, 0~24)")]
        public float realSkyHour = 21f;
        [Tooltip("관측 위치(위도, 경도). 기본은 서울")]
        public float realSkyLatitude = 37.57f;
        public float realSkyLongitude = 126.98f;
        [Tooltip("체험 공간의 정면(+Z)에 올 방위(도, 북 0·동 90·남 180·서 270). 동쪽(90)이면 겨울밤 은하수가 정면 지평선에서 떠오르고, 남쪽(180)이면 은하수가 좌우로만 지나 정면에서는 보이지 않는다")]
        public float realSkyForwardAzimuth = 90f;
        [Tooltip("어두운 별을 끌어올리는 정도(0~0.7). 실제 하늘은 어두운 별이 많아 휑해 보일 수 있다")]
        [Range(0f, 0.7f)] public float realSkyFaintBoost = 0.25f;

        // ------------------------------------------------------------------ 진짜 별자리 모드

        [Header("진짜 별자리 모드")]
        [Tooltip("손을 들면 '나만의 별자리 / 진짜 별자리'를 고르게 한다. 끄면 바로 나만의 별자리로 간다")]
        public bool enableRealMode = true;
        [Tooltip("고를 수 있는 별자리: 오늘 저녁 이 고도(도) 위에 떠 있는 것")]
        public float realMinAltitude = 25f;
        [Tooltip("한 번에 보여 주는 별자리 수")]
        public int realChoiceCount = 3;
        [Tooltip("따라 잇기에서 모양 별 말고 헷갈리게 하는 별 수")]
        public int realDistractors = 6;
        [Tooltip("따라 잇기에서 별자리가 차지하는 최대 너비(도)")]
        public float realFigureWidth = 70f;
        [Tooltip("실제 자리로 돌려보낸 뒤 그 자리를 보여 주는 시간(초)")]
        public float realLookSeconds = 4f;
        [Tooltip("마지막 화면(몇 번째로 찾았는지, 이어 하기) 유지 시간(초)")]
        public float realEndSeconds = 15f;
        [Tooltip("모드 고르기 아이콘 사이 간격(m)")]
        public float modeSpacing = 0.3f;
        [Tooltip("은빛 도감: 누군가 찾은 별자리를 대기 화면 하늘에 은빛 선으로 남긴다")]
        public bool showFoundFigures = true;
        [Range(0f, 2f)] public float foundFigureBrightness = 0.45f;
        public Color realFigureColor = new Color(0.78f, 0.86f, 1f);
        public Color modeOwnColor = new Color(1f, 0.85f, 0.5f);
        public Color modeRealColor = new Color(0.7f, 0.85f, 1f);

        // ------------------------------------------------------------------ 무인 전시

        [Header("무인 장기 전시")]
        [Tooltip("'남기기'를 고르면 별자리가 모두의 하늘 제자리로 날아간다. 끄면 예전처럼 카드 미리보기만 띄운다")]
        public bool enableSkyAscend = true;
        [Tooltip("하늘로 날아가는 시간(초)")]
        public float ascendSeconds = 4f;
        [Tooltip("번호를 기다리다 이 시간(초)이 지나면 서버 번호 없이 날아간다")]
        public float ascendWaitMaxSeconds = 9f;
        [Tooltip("휴대폰으로 들어가는 '내 별자리 찾기' 주소(화면에 보이는 그대로)")]
        public string findAddress = "constellation-vr.pages.dev";
        [Tooltip("낭독에서 주소를 읽는 방법")]
        public string findAddressSpoken = "컨스텔레이션 브이알 점 페이지스 점 데브";
        [Tooltip("마지막 화면을 낭독한다")]
        public bool narrateFindAddress = true;
        [Tooltip("헤드셋을 벗은 채로 이 시간(초)이 지나면 체험을 버리고 대기 화면으로 돌아간다")]
        public float headsetOffResetSeconds = 10f;
        [Tooltip("컨트롤러를 든 채로 들어오면 내려놓으라고 안내한다")]
        public bool warnControllers = true;

        // ------------------------------------------------------------------ 문구

        [Header("안내 문구 (F-15)")]
        public string msgIdle = "손을 눈앞으로 들어 보세요";
        public string msgTitle = "Constellation";
        public string msgHandCheck = "손을 찾고 있어요";
        public string msgHandLost = "손이 보이지 않아요. 눈앞으로 들어 주세요";
        public string msgKeywordQuestion = "어떤 별자리를 만들까요?";
        public string msgKeywordHint = "엄지와 검지로 하나를 집어 보세요";
        public string msgDrawingHint = "엄지와 검지로 별을 집어 이어 보세요";
        public string msgDrawingHintCanFinish = "소원을 빌듯이 두 손을 모으거나 아래의 '완성' 별을 집으면 완성돼요";
        [Tooltip("'완성' 별을 껐을 때 쓰는 문구")]
        public string msgDrawingHintHandsOnly = "소원을 빌듯이 두 손을 모으면 별자리가 완성돼요";
        public string msgMissHint = "별에 손끝을 더 가까이 대고 집어 보세요";
        public string msgFinishLabel = "완성";
        public string msgNeedMoreStars = "별을 더 이어주세요";
        [Tooltip("{0} 자리에 최대 별 개수가 들어간다")]
        public string msgTooManyStars = "별은 {0}개까지 이을 수 있어요. 소원을 빌듯이 두 손을 모아 완성해 보세요";
        public string msgUndoHintSwipe = "손바닥을 옆으로 쓸면 마지막 별을 지워요";
        public string msgUndoHintMiddlePinch = "엄지와 중지를 맞대면 마지막 별을 지워요";
        public string msgUndoHintLeftPinch = "왼손으로 살짝 집으면 마지막 선이, 길게 쥐면 전부 지워져요";
        public string msgDrawingHintRightHand = "오른손 엄지와 검지로 별을 집어 이어 보세요";
        public string msgDrawingHintAnyHand = "어느 손으로든 엄지와 검지로 별을 하나씩 집어 이어 보세요";
        // 주먹 안내는 한 줄로 짧게. 길게 쥐면 전부 지워진다는 것은 쥐고 있는 동안(msgClearHolding) 알려 준다.
        public string msgUndoHintFist = k_UndoHintFistV7;
        const string k_UndoHintFistV7 = "오른손 주먹을 쥐었다 펴면 마지막 별이 지워져요";
        public string msgBackHint = k_BackHintV7;
        const string k_BackHintV7 = "왼손 주먹을 쥐고 있으면 종류 고르기로 돌아가요";
        public string msgClearHolding = "계속 쥐고 있으면 별이 모두 지워져요";
        public string msgBackHolding = "계속 쥐고 있으면 이전으로 돌아가요";
        public string msgCleared = "처음부터 다시 이어 보세요";
        public string msgDragHint = "집은 채로 다음 별까지 끌어서 놓아도 이어져요";
        public string msgFinishGuide = "아래의 '완성' 별을 집으면 별자리가 완성돼요";
        public string msgChoiceHint = k_ChoiceHintV6;
        // '다시 만들기'는 별자리 종류 고르기부터 다시 시작한다.
        const string k_ChoiceHintV6 = "마음에 들면 '남기기', 종류부터 다시 고르려면 '다시 만들기'를 집어 보세요";
        public string msgChoiceHintConfirmOnly = "'남기기'를 집으면 별자리 카드가 만들어져요";
        public string msgConfirmLabel = "남기기";
        public string msgRedoLabel = "다시 만들기";
        public string msgIdleWarning = "아직 계신가요? 손을 움직여 주세요";
        public string msgAiWaiting = "별빛이 이야기를 모으고 있어요";
        public string msgCardWaiting = "카드를 준비하고 있어요";
        [Tooltip("{0} 자리에 번호가 들어간다")]
        public string msgCardNumber = "{0}번째 별자리";
        [Tooltip("모두의 하늘 이름표. {0}: 이름, {1}: 번호")]
        public string msgSharedSkyLabel = "{0} · {1}번째";
        public string msgCardReady = "모니터의 QR을 찍으면 카드를 받을 수 있어요";
        [Tooltip("헤드셋 안에 QR을 띄울 때 쓰는 문구")]
        public string msgCardReadyWithQr = "QR을 찍으면 카드를 받을 수 있어요";
        public string msgGoodbye = "함께해 주셔서 고마워요";
        public string msgAscending = "별자리를 모두의 하늘에 올리고 있어요";
        [Tooltip("{0}: 이름, {1}: 이/가")]
        public string msgAscended = "{0}{1} 모두의 하늘에 남았어요";
        [Tooltip("서버에 올라가지 못했을 때")]
        public string msgAscendedOffline = "이번 별자리는 이 하늘에만 남았어요";
        [Tooltip("{0}: 주소, {1}: 이름, {2}: 을/를")]
        public string msgFindCard = k_FindCardV5;
        // 주소는 줄이 바뀌다 끊기면 옮겨 치기 어려우므로 혼자 한 줄에 둔다.
        const string k_FindCardV5 = "휴대폰으로 아래 주소에 들어가\n<b>{0}</b>\n'{1}'{2} 찾아보세요";
        [Tooltip("마지막 화면 낭독. {0}: 이름, {1}: 이/가, {2}: 주소(읽는 법)")]
        public string msgFindNarration = "{0}{1} 모두의 하늘에 남았어요. 휴대폰에서 {2}에 들어가, 이름으로 찾아보세요.";
        public string msgControllers = "컨트롤러를 내려놓고 두 손을 눈앞으로 들어 보세요";
        [Header("시범 손 이름표와 음성 안내")]
        public string msgLabelPinch = "집기";
        public string msgLabelDrag = "끌어서 잇기";
        public string msgLabelLeftTap = "왼손으로 살짝 집기";
        public string msgLabelFistUndo = "오른손 주먹: 지우기";
        public string msgLabelFistBack = "왼손 주먹: 돌아가기";
        public string msgLabelHandsTogether = "두 손 모으기";
        public string msgVoiceKeyword = "엄지와 검지로 마음에 드는 것을 하나 집어 보세요";
        public string msgVoiceFirstStar = "엄지와 검지로 별을 집어 보세요";
        public string msgVoiceFinish = "소원을 빌듯이 두 손을 모으면 별자리가 완성돼요";
        public string msgVoiceChoice = "마음에 들면 남기기를 집어 보세요";
        public string msgVoiceLookUp = "위를 올려다보세요";
        [Header("진짜 별자리 문구")]
        public string msgModeQuestion = "어떤 별자리를 만나 볼까요?";
        // 아이콘 아래 글자는 줄을 저절로 바꾸지 않으므로(낱말 중간에서 끊기지 않게) 설명은 직접 두 줄로 나눈다.
        public string msgModeOwn = k_ModeOwnV5;
        const string k_ModeOwnV5 = "나만의 별자리\n<size=70%>별을 이어\n나만의 모양을 만들어요</size>";
        public string msgModeReal = k_ModeRealV5;
        const string k_ModeRealV5 = "진짜 별자리\n<size=70%>오늘 밤 하늘의\n별자리를 따라 이어요</size>";
        public string msgRealQuestion = k_RealQuestionV5;
        const string k_RealQuestionV5 = "오늘 밤 어떤 별자리를 찾아볼까요?";
        public string msgRealTraceHint = "깜빡이는 별부터 차례로 집어 이어 보세요";
        public string msgRealWrong = "깜빡이는 별을 집어 보세요";
        [Tooltip("{0}: 이름, {1}: 은/는, {2}: 방향(남동쪽 등)")]
        public string msgRealFly = "{0}{1} 오늘 밤 {2} 하늘에 있어요";
        [Tooltip("{0}: 이름, {1}: 을/를, {2}: 번호")]
        public string msgRealFound = "{0}{1} 찾은 {2}번째 사람이에요";
        [Tooltip("{0}: 이름, {1}: 을/를")]
        public string msgRealFoundNoNumber = "{0}{1} 찾았어요";
        [Tooltip("{0}: 주소, {1}: 이름, {2}: 을/를")]
        public string msgRealFindCard = k_RealFindCardV5;
        // '나만의 별자리도 만들어 볼까요?'는 버튼('나만의 별자리 만들기')과 낭독이 대신 말하므로 뺐다(줄이 넘치던 원인).
        const string k_RealFindCardV5 = "휴대폰으로 <b>{0}</b> 에 들어가면\n'진짜 별자리'에서 '{1}'{2} 다시 볼 수 있어요";
        [Tooltip("{0}: 주소(읽는 법)")]
        public string msgRealFindNarration = "휴대폰에서 {0}에 들어가면, 진짜 별자리에서 다시 볼 수 있어요. 나만의 별자리도 만들어 볼까요?";
        public string msgRealContinue = "나만의 별자리 만들기";
        public string msgRealDone = "마치기";
        public string msgVoiceRealTrace = "깜빡이는 별을 엄지와 검지로 집어 보세요";

        // ------------------------------------------------------------------ 비주얼

        [Header("색")]
        public Color skyZenithColor = new Color(0.012f, 0.02f, 0.075f);
        public Color skyHorizonColor = new Color(0.11f, 0.09f, 0.27f);
        [Tooltip("지평선의 대기광과 먼 능선에 섞이는 안개 색")]
        public Color skyHazeColor = new Color(0.34f, 0.27f, 0.50f);
        [Tooltip("호수에 비친 하늘에 곱하는 색")]
        public Color waterTint = new Color(0.42f, 0.48f, 0.70f);
        [Tooltip("발밑 땅의 색")]
        public Color groundColor = new Color(0.004f, 0.005f, 0.014f);
        public Color hillColor = new Color(0.006f, 0.008f, 0.025f);
        public Color starColor = new Color(0.78f, 0.86f, 1.0f);
        public Color starHoverColor = new Color(1.0f, 1.0f, 1.0f);
        public Color starSelectedColor = new Color(1.0f, 0.86f, 0.5f);
        public Color lineColor = new Color(1.0f, 0.9f, 0.62f);
        public Color textColor = new Color(0.96f, 0.95f, 1.0f);
        public Color textAccentColor = new Color(1.0f, 0.88f, 0.58f);
        [Tooltip("손 색. 별(푸른 흰색)·선(금색)과 헷갈리지 않게 민트 계열로 둔다")]
        public Color handColor = new Color(0.35f, 1.0f, 0.78f);
        [Tooltip("엄지 끝 강조색")]
        public Color thumbTipColor = new Color(1.0f, 0.45f, 0.75f);
        [Tooltip("검지 끝 강조색")]
        public Color indexTipColor = new Color(0.55f, 1.0f, 0.45f);

        [Header("손 표시 (기기 테스트 후 조정)")]
        [Tooltip("손가락 선의 굵기(m)")]
        public float handFingerWidth = 0.013f;
        [Tooltip("손바닥 면의 불투명도(0이면 테두리만)")]
        [Range(0f, 0.6f)] public float handPalmOpacity = 0.14f;
        [Tooltip("엄지·검지 끝이 핀치 시작 거리에서 이만큼 떨어진 곳부터 빛이 모이기 시작한다(m)")]
        public float pinchHintRange = 0.06f;

        [Header("후처리 (기기 성능 테스트 후 조정)")]
        [Tooltip("URP 후처리(블룸·비네트·색 보정)를 켠다. 품질 단계가 High일 때만 적용된다. Quest에서는 화면 전체를 여러 번 다시 그려 비용이 크므로 기본은 끔")]
        public bool usePostProcessing = false;
        [Tooltip("블룸 세기. 별빛이 번지는 정도")]
        public float bloomIntensity = 0.9f;
        [Tooltip("이 밝기보다 밝은 곳만 번진다. 낮추면 더 많이 번지지만 화면이 뿌옇게 된다")]
        public float bloomThreshold = 0.8f;
        [Tooltip("번짐이 퍼지는 넓이")]
        [Range(0f, 1f)] public float bloomScatter = 0.65f;
        [Tooltip("블룸을 4분의 1 해상도에서 계산한다(가볍다). 끄면 2분의 1 해상도(무겁고 선명하다)")]
        public bool bloomQuarterResolution = true;
        [Tooltip("블룸 반복 횟수. 적을수록 가볍다")]
        [Range(2, 6)] public int bloomIterations = 3;
        [Tooltip("후처리 비네트 세기. 하늘 셰이더의 비네트(skyVignette)와 겹치므로 작게 둔다. 0이면 끈다")]
        [Range(0f, 1f)] public float vignetteIntensity = 0.15f;
        [Tooltip("Neutral 톤매핑을 켠다. URP 에셋에서 HDR을 켰을 때만 의미가 있다(지금 프로젝트는 HDR 꺼짐)")]
        public bool postTonemapping = false;
        [Tooltip("후처리 대비와 채도 보정")]
        public float postContrast = 8f;
        public float postSaturation = 6f;
        [Tooltip("필름 그레인 세기. VR에서는 두 눈에 다른 잡음이 보여 거슬릴 수 있으므로 기본은 0(끔)")]
        [Range(0f, 1f)] public float filmGrainIntensity = 0f;
        [Tooltip("하늘에 떠다니는 먼지 별빛 입자 수. 0이면 끈다. 품질 단계가 Low면 꺼진다")]
        public int ambientParticleCount = 120;

        // ------------------------------------------------------------------ 사운드

        [Header("사운드 (F-14)")]
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float ambientVolume = 0.35f;
        [Tooltip("결과 화면에서 줄어든 배경음 크기")]
        [Range(0f, 1f)] public float ambientDuckedVolume = 0.12f;
        [Range(0f, 1f)] public float effectVolume = 0.7f;
        [Tooltip("밤의 환경음(풀벌레, 바람, 먼 물소리)을 켠다")]
        public bool enableNatureAmbience = true;
        [Tooltip("환경음 전체 크기")]
        [Range(0f, 1f)] public float natureVolume = 0.6f;
        [Range(0f, 1f)] public float cricketsVolume = 0.8f;
        [Range(0f, 1f)] public float windVolume = 0.55f;
        [Range(0f, 1f)] public float waterVolume = 0.35f;
        [Tooltip("핀치할 때 나는 작은 틱 소리의 크기. 0이면 끈다")]
        [Range(0f, 1f)] public float pinchVolume = 0.3f;
        [Tooltip("비워 두면 코드로 만든 소리를 쓴다. 파일로 바꾸려면 여기에 넣는다")]
        public AudioClip ambientClip;
        [Tooltip("환경음을 녹음 파일로 바꾸려면 여기에 넣는다(이음매 없이 반복되는 파일)")]
        public AudioClip cricketsClip;
        public AudioClip windClip;
        public AudioClip waterClip;
        public AudioClip starGrabClip;
        public AudioClip lineConnectClip;
        public AudioClip undoClip;
        public AudioClip pinchClip;
        public AudioClip keywordSelectClip;
        public AudioClip completeClip;
        public AudioClip resultClip;

        // ------------------------------------------------------------------ 개발용

        [Header("개발용")]
        [Tooltip("에디터에서 헤드셋 없이 마우스·키보드로 손을 흉내 낸다")]
        public bool editorSimulation = true;
        [Tooltip("프레임 수와 프레임 시간을 시야 아래에 띄운다. 기기에서 72fps가 나오는지 볼 때 켜고, 전시 빌드에서는 반드시 끈다")]
        public bool showFpsOverlay = false;
        [Tooltip("상태 전환을 콘솔에 남긴다")]
        public bool logStateChanges = true;

        /// <summary>잡는 별의 고도 상한. 세로로 긴 모양도 그릴 수 있게 넓히되, 고개를 크게 젖히지 않게 이보다 위에는 두지 않는다.</summary>
        public const float StarElevationHardMax = 55f;

        readonly StarZonePreset m_ActiveZone = new StarZonePreset();

        /// <summary>
        /// 지금 자세에 맞는 별 구역. 상한은 45도로 자르고, 하한은 능선 위로 올린다.
        /// </summary>
        public StarZonePreset ActiveStarZone
        {
            get
            {
                StarZonePreset source = posture == PlayPosture.Seated ? seatedZone : posture == PlayPosture.Custom ? customZone : standingZone;
                if (source == null)
                    source = m_ActiveZone;
                float max = Mathf.Min(source.elevationMax, StarElevationHardMax);
                float min = Mathf.Max(source.elevationMin, ridgeMaxElevation + starRidgeMargin);
                // 구역이 너무 얇아지지 않게 최소 8도의 높이를 남긴다.
                if (min > max - 8f)
                    min = max - 8f;
                m_ActiveZone.elevationMin = min;
                m_ActiveZone.elevationMax = max;
                m_ActiveZone.azimuthHalfRange = Mathf.Clamp(source.azimuthHalfRange, 10f, 90f);
                m_ActiveZone.distance = Mathf.Clamp(source.distance, 0.2f, 1f);
                return m_ActiveZone;
            }
        }

        /// <summary>이번 체험에 쓸 말투를 서버가 받는 값(folk, fairy, poetic)으로 돌려준다.</summary>
        public string PickStoryTone()
        {
            StoryTone tone = storyTone;
            if (tone == StoryTone.Random)
                tone = (StoryTone)UnityEngine.Random.Range(0, 3);
            switch (tone)
            {
                case StoryTone.FairyTale: return "fairy";
                case StoryTone.Poetic: return "poetic";
                default: return "folk";
            }
        }

        public KeywordDefinition FindKeyword(string id)
        {
            if (keywords == null)
                return null;
            for (int i = 0; i < keywords.Length; i++)
            {
                if (keywords[i] != null && keywords[i].id == id)
                    return keywords[i];
            }
            return null;
        }
    }
}
