using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Constellation
{
    /// <summary>
    /// 세션 상태 머신(F-01). 상태 전환은 이 스크립트에서만 한다.
    /// 다른 스크립트는 이벤트로 알리기만 하고, 여기서 다음 상태를 정한다.
    /// 체험이 끝나면 모든 값을 비우고 Idle로 돌아간다.
    /// </summary>
    public class SessionController : MonoBehaviour
    {
        // AppBootstrap이 넣어 준다.
        [NonSerialized] public ConstellationConfig config;
        [NonSerialized] public Transform head;
        [NonSerialized] public HandInput hands;
        [NonSerialized] public GuideUI guide;
        [NonSerialized] public GestureDetector gestures;
        [NonSerialized] public KeywordSelector keywordSelector;
        [NonSerialized] public StarField starField;
        [NonSerialized] public ConstellationDrawer drawer;
        [NonSerialized] public CompletionEffect completionEffect;
        [NonSerialized] public GestureGuide gestureGuide;
        [NonSerialized] public FinishButton finishButton;
        [NonSerialized] public FinishButton confirmButton;
        [NonSerialized] public FinishButton redoButton;
        [NonSerialized] public CaptureService capture;
        [NonSerialized] public AiClient aiClient;
        [NonSerialized] public NarrationClient narration;
        [NonSerialized] public FallbackStore fallback;
        [NonSerialized] public GatherEffect gatherEffect;
        [NonSerialized] public ResultView resultView;
        [NonSerialized] public CardService cardService;
        [NonSerialized] public SharedSky sharedSky;
        [NonSerialized] public SkyAscend skyAscend;
        [NonSerialized] public VoicePrompts voicePrompts;
        [NonSerialized] public EdgeArrow edgeArrow;
        [NonSerialized] public KeywordSelector choiceSelector;
        [NonSerialized] public RealFigures realFigures;
        [NonSerialized] public RealRecordService realRecord;
        [NonSerialized] public KeywordSky keywordSky;
        [NonSerialized] public AudioManager audioManager;

        /// <summary>상태가 바뀐 뒤에 알린다(이전 상태, 새 상태).</summary>
        public event Action<SessionState, SessionState> StateChanged;

        public SessionState State { get; private set; }

        // ---- 체험 한 번의 데이터. ResetSession에서 모두 비운다.
        KeywordDefinition m_Keyword;
        Vector3 m_AnchorPosition;
        Quaternion m_AnchorRotation = Quaternion.identity;
        int m_StarCount;
        byte[] m_CaptureJpeg;
        Texture2D m_CaptureTexture;
        // 별자리 모양(0~1로 맞춘 점들). 카드와 함께 올려 모두의 하늘에 쌓는다.
        System.Collections.Generic.List<Vector2> m_Shape;
        string m_ResultName;
        string m_ResultStory;
        bool m_AiDone;
        // 결과 화면의 고르기: 버튼을 띄웠는지, 이번 체험에서 다시 만든 횟수
        bool m_ChoiceShown;
        // 낭독이 조용해진 시각(고르기 버튼은 낭독이 끝나고 잠시 뒤에 띄운다)
        float m_NarrationQuietSince = -1f;
        // 이번 이야기를 목소리로 들었는지. 못 들었으면(낭독 실패·서버 없음) 글을 읽을 시간을 더 준다.
        bool m_NarrationHeard;
        // 낭독이 없을 때 이야기를 읽는 속도(글자/초). 화면에 다 나오는 속도(28자/초)보다 훨씬 느리다.
        const float k_ReadCharsPerSecond = 12f;
        // 튜토리얼: 이번 체험에서 이미 해낸 동작(해낸 동작은 시범을 늦게 보여 준다)
        bool m_DidPinchKeyword;
        bool m_DidDrag;
        bool m_ShowedUndoDemo;
        float m_UndoDemoUntil;
        // 왼손 주먹(돌아가기) 시범을 이번 체험에서 보여 줬는지, 언제까지 보여 줄지
        bool m_ShowedBackDemo;
        float m_BackDemoUntil;
        float m_ChoiceShownTime;
        int m_RedoCount;
        bool m_CardQrShown;
        float m_CardReadyTime;
        // 하늘에 올리기: 날려 보냈는지, 마지막 화면을 띄웠는지, 모두의 하늘에 더했는지
        bool m_AscendLaunched;
        int m_AscendNumber;
        bool m_FinalShown;
        /// <summary>'나만의 별자리' 마지막 화면(찾기 주소)이 떠 있는지. 스크린샷 촬영에서 쓴다.</summary>
        public bool FinalShown { get { return State == SessionState.Card && m_FinalShown; } }
        float m_FinalShownTime;
        bool m_AddedToSky;

        // ---- 무인 운영: 헤드셋을 벗었는지, 컨트롤러를 들고 있는지
        float m_HeadsetOffSince = -1f;
        float m_PausedAt = -1f;
        float m_NextControllerCheck;
        bool m_ControllersHeld;
        readonly List<InputDevice> m_DeviceBuffer = new List<InputDevice>();

        // ---- 안내: 이번 체험에서 이미 들려준 음성 안내, 화살표가 가리킬 곳
        readonly HashSet<string> m_VoiceSaid = new HashSet<string>();
        Vector3 m_AscendTargetCenter;
        Vector3 m_FinalPanelPosition;

        // ---- 진짜 별자리
        string m_ChoiceId;
        float m_ChoiceTime;
        RealConstellation m_Real;
        readonly List<RealConstellation> m_RealChoices = new List<RealConstellation>();
        int m_TraceStep;
        bool m_TraceDone;
        float m_TraceDoneTime;
        bool m_RealArrived;
        float m_RealArriveTime;
        Vector3 m_RealSkyCenter;
        string m_RealDirection;

        RealSky Sky { get { return RealSky.Get(config); } }
        bool UseRealMode { get { return config.enableRealMode && choiceSelector != null && Sky != null; } }

        // ---- 타이머
        float m_StateEnterTime;
        float m_LastActivityTime;
        float m_LastStarTime;
        float m_NoHandSeconds;
        float m_HandHoldSeconds;
        float m_KeywordChosenTime = -1f;
        float m_IdleReadyTime;
        bool m_Started;

        float Now { get { return Time.unscaledTime; } }
        float StateSeconds { get { return Now - m_StateEnterTime; } }

        /// <summary>AppBootstrap이 참조를 다 넣은 뒤 한 번 부른다.</summary>
        public void Begin()
        {
            hands.PinchStarted += OnPinchStarted;
            keywordSelector.Selected += OnKeywordSelected;
            drawer.StarAdded += OnStarAdded;
            drawer.MaxReached += OnMaxStarsReached;
            drawer.Undone += OnUndone;
            gestures.HandsTogether += OnHandsTogether;
            gestures.UndoRequested += OnUndoRequested;
            completionEffect.StarReached += OnCompletionStarReached;
            drawer.Missed += OnMissed;
            finishButton.Pressed += OnFinishPressed;
            confirmButton.Pressed += OnConfirmPressed;
            redoButton.Pressed += OnRedoPressed;
            gestures.ClearRequested += OnClearRequested;
            gestures.BackRequested += OnBackRequested;
            if (skyAscend != null)
                skyAscend.Arrived += OnAscendArrived;
            if (choiceSelector != null)
                choiceSelector.Selected += OnChoiceSelected;
            drawer.GuidedWrong += OnGuidedWrong;

            if (voicePrompts != null)
                voicePrompts.Preload(new[] { config.msgVoiceKeyword, config.msgVoiceFirstStar, config.msgVoiceFinish, config.msgVoiceChoice, config.msgVoiceLookUp });

            m_Started = true;
            State = SessionState.Idle;
            m_StateEnterTime = Now;
            Enter(SessionState.Idle);
        }

        void OnDestroy()
        {
            if (hands != null)
                hands.PinchStarted -= OnPinchStarted;
            if (keywordSelector != null)
                keywordSelector.Selected -= OnKeywordSelected;
            if (drawer != null)
            {
                drawer.StarAdded -= OnStarAdded;
                drawer.MaxReached -= OnMaxStarsReached;
                drawer.Undone -= OnUndone;
                drawer.Missed -= OnMissed;
            }
            if (completionEffect != null)
                completionEffect.StarReached -= OnCompletionStarReached;
            if (finishButton != null)
                finishButton.Pressed -= OnFinishPressed;
            if (confirmButton != null)
                confirmButton.Pressed -= OnConfirmPressed;
            if (redoButton != null)
                redoButton.Pressed -= OnRedoPressed;
            if (gestures != null)
            {
                gestures.HandsTogether -= OnHandsTogether;
                gestures.UndoRequested -= OnUndoRequested;
                gestures.ClearRequested -= OnClearRequested;
                gestures.BackRequested -= OnBackRequested;
            }
            if (skyAscend != null)
                skyAscend.Arrived -= OnAscendArrived;
            if (choiceSelector != null)
                choiceSelector.Selected -= OnChoiceSelected;
            if (drawer != null)
                drawer.GuidedWrong -= OnGuidedWrong;
            ReleaseCapture();
        }

        // ================================================================ 상태 전환

        void Go(SessionState next)
        {
            SessionState previous = State;
            Exit(previous);
            guide.ClearFloor();
            State = next;
            m_StateEnterTime = Now;
            m_LastActivityTime = Now;
            if (config.logStateChanges)
                Debug.Log("[Constellation] " + previous + " → " + next);
            Enter(next);
            audioManager.SetScene(SceneFor(next));
            if (StateChanged != null)
                StateChanged(previous, next);
        }

        // 단계마다 배경음과 환경음의 균형이 달라진다.
        static AudioScene SceneFor(SessionState state)
        {
            switch (state)
            {
                case SessionState.KeywordSelect:
                case SessionState.Drawing:
                case SessionState.ModeSelect:
                case SessionState.RealSelect:
                case SessionState.RealTrace:
                    return AudioScene.Drawing;
                case SessionState.RealFly:
                case SessionState.RealStory:
                case SessionState.RealEnd:
                    return AudioScene.Result;
                case SessionState.Capture:
                case SessionState.AiRequest:
                    return AudioScene.Waiting;
                case SessionState.Result:
                case SessionState.Card:
                    return AudioScene.Result;
                default:
                    return AudioScene.Idle;
            }
        }

        void Enter(SessionState state)
        {
            switch (state)
            {
                case SessionState.Idle:
                    ResetSession();
                    // 대기 화면으로 돌아올 때마다 모두의 하늘과 은빛 도감을 새로 받아 온다.
                    sharedSky.Refresh();
                    if (realFigures != null)
                    {
                        realFigures.Refresh();
                        realFigures.Highlight(null);
                        realFigures.SetFoundLevel(1f);
                    }
                    guide.SetElevation(config.guideElevationIdle);
                    guide.SetTitle(config.msgTitle);
                    guide.SetHint(Now < m_IdleReadyTime ? config.msgGoodbye : config.msgIdle);
                    break;

                case SessionState.HandCheck:
                    m_HandHoldSeconds = 0f;
                    m_NoHandSeconds = 0f;
                    guide.SetHint(config.msgHandCheck);
                    break;

                case SessionState.KeywordSelect:
                    PlaceAnchor();
                    m_KeywordChosenTime = -1f;
                    guide.SetElevation(config.guideElevation);
                    guide.SetTitle(config.msgKeywordQuestion);
                    guide.SetHint(config.msgKeywordHint);
                    keywordSelector.Show(m_AnchorPosition, m_AnchorRotation);
                    break;

                case SessionState.Drawing:
                    guide.SetTitle(string.Empty);
                    guide.SetHint(DrawingHint());
                    drawer.Begin();
                    gestures.ResetGestures();
                    gestures.Detecting = true;
                    break;

                case SessionState.Capture:
                    guide.SetHint(string.Empty);
                    guide.ClearAlert();
                    break;

                case SessionState.ModeSelect:
                    PlaceAnchor();
                    EnterModeSelect();
                    break;

                case SessionState.RealSelect:
                    EnterRealSelect();
                    break;

                case SessionState.RealTrace:
                    EnterRealTrace();
                    break;

                case SessionState.RealFly:
                    EnterRealFly();
                    break;

                case SessionState.RealStory:
                    EnterRealStory();
                    break;

                case SessionState.RealEnd:
                    EnterRealEnd();
                    break;

                case SessionState.AiRequest:
                    guide.SetHint(config.msgAiWaiting);
                    m_AiDone = false;
                    starField.SetCandidatesVisible(false);
                    gatherEffect.Play(starField.GetSelectionCenter(drawer.SelectedIndices), config.ActiveStarZone.distance * 0.9f);
                    aiClient.Request(m_Keyword.id, m_StarCount, m_CaptureJpeg, config.PickStoryTone(), m_Shape, OnAiResult);
                    break;

                case SessionState.Result:
                    EnsureResult();
                    guide.ClearAlert();
                    guide.SetTitle(string.Empty);
                    guide.SetHint(string.Empty);
                    starField.SetCandidatesVisible(false);
                    starField.RaiseToSky(true);
                    resultView.Show(m_ResultName, m_ResultStory, m_AnchorPosition, m_AnchorRotation);
                    m_ChoiceShown = false;
                    m_NarrationQuietSince = -1f;
                    m_NarrationHeard = false;
                    // 고르기를 쓰지 않으면 예전처럼 바로 올린다. 쓰면 '남기기'를 고른 뒤에 올린다(다시 만들면 올리지 않는다).
                    if (!config.enableRedoChoice)
                        cardService.Prepare(m_Keyword.id, m_ResultName, m_ResultStory, m_CaptureJpeg, m_Shape);
                    audioManager.PlayResult();
                    // 이야기 글자가 나타나기 시작할 때쯤부터 읽는다(ResultView의 이야기 지연과 같은 값).
                    narration.Play(m_ResultStory, ResultView.StoryDelaySeconds);
                    break;

                case SessionState.Card:
                    m_CardQrShown = false;
                    m_CardReadyTime = -1f;
                    if (UseAscend)
                    {
                        BeginAscend();
                        break;
                    }
                    if (!cardService.HasFailed)
                    {
                        resultView.Hide();
                        cardService.Show(m_AnchorPosition, m_AnchorRotation, m_CaptureTexture, m_ResultName, m_ResultStory);
                        // 안내 문구는 카드 안에 있으므로 하늘의 안내는 비운다.
                        guide.SetHint(string.Empty);
                    }
                    break;
            }
        }

        void Exit(SessionState state)
        {
            switch (state)
            {
                case SessionState.KeywordSelect:
                    keywordSelector.Hide();
                    gestureGuide.Hide();
                    break;

                case SessionState.Drawing:
                    drawer.End();
                    gestures.Detecting = false;
                    gestureGuide.Hide();
                    finishButton.Hide();
                    break;

                case SessionState.AiRequest:
                    gatherEffect.Stop();
                    break;

                case SessionState.ModeSelect:
                case SessionState.RealSelect:
                    choiceSelector.Hide();
                    gestureGuide.Hide();
                    break;

                case SessionState.RealTrace:
                    drawer.End();
                    gestureGuide.Hide();
                    break;

                case SessionState.RealStory:
                    resultView.Hide();
                    break;

                case SessionState.RealEnd:
                    confirmButton.Hide();
                    redoButton.Hide();
                    confirmButton.SetLabel(config.msgConfirmLabel);
                    redoButton.SetLabel(config.msgRedoLabel);
                    guide.SetTitle(string.Empty);
                    guide.SetHint(string.Empty);
                    narration.Stop();
                    if (skyAscend != null)
                        skyAscend.Stop();
                    break;

                case SessionState.Result:
                    confirmButton.Hide();
                    redoButton.Hide();
                    gestureGuide.Hide();
                    break;

                case SessionState.Card:
                    // 아직 하늘에 더하지 못했으면(중간에 떠났거나 올리기를 쓰지 않을 때) 지금 더한다.
                    // 서버에 올라간 것은 번호 자리에, 못 올라간 것은 이번 실행 동안만 남는다.
                    if (!m_AddedToSky && m_Keyword != null)
                        sharedSky.AddArrived(cardService.IsReady ? cardService.CardNumber : 0, m_ResultName, m_Keyword.id, m_Shape);
                    m_AddedToSky = true;
                    if (skyAscend != null)
                        skyAscend.Stop();
                    // 체험이 끝났다. 같은 사람이 손을 든 채로 곧바로 다시 시작되지 않게 잠시 쉰다.
                    m_IdleReadyTime = Now + config.endCooldownSeconds;
                    break;
            }
        }

        // ================================================================ 상태별 갱신

        void Update()
        {
            if (!m_Started)
                return;

            m_NoHandSeconds = hands.AnyHandTracked ? 0f : m_NoHandSeconds + Time.unscaledDeltaTime;
            UpdatePresence();
            UpdateControllers();
            UpdateGuidance();
            gestures.BackEnabled = CanGoBack();

            switch (State)
            {
                case SessionState.Idle: UpdateIdle(); break;
                case SessionState.HandCheck: UpdateHandCheck(); break;
                case SessionState.KeywordSelect: UpdateKeywordSelect(); break;
                case SessionState.Drawing: UpdateDrawing(); break;
                case SessionState.Capture: UpdateCapture(); break;
                case SessionState.AiRequest: UpdateAiRequest(); break;
                case SessionState.Result: UpdateResult(); break;
                case SessionState.Card: UpdateCard(); break;
                case SessionState.ModeSelect: UpdateChoice(); break;
                case SessionState.RealSelect: UpdateChoice(); break;
                case SessionState.RealTrace: UpdateRealTrace(); break;
                case SessionState.RealFly: UpdateRealFly(); break;
                case SessionState.RealStory: UpdateRealStory(); break;
                case SessionState.RealEnd: UpdateRealEnd(); break;
            }
        }

        void UpdateIdle()
        {
            if (Now < m_IdleReadyTime)
                return;
            guide.SetHint(m_ControllersHeld && !hands.AnyHandTracked ? config.msgControllers : config.msgIdle);

            // 인사(endCooldownSeconds)가 끝나면 손이 보이는 대로 바로 받는다. 예전에는 손을 한 번 내렸다 올리거나
            // 10초를 더 기다려야 해서, 손이 보이는데도 "손을 들어 보세요"가 떠 있고 바로 시작되지 않았다.
            if (hands.AnyHandTracked)
                Go(SessionState.HandCheck);
        }

        void UpdateHandCheck()
        {
            if (hands.AnyHandTracked)
            {
                guide.ClearAlert();
                m_HandHoldSeconds += Time.unscaledDeltaTime;
                if (m_HandHoldSeconds >= config.handCheckHoldSeconds)
                    Go(UseRealMode ? SessionState.ModeSelect : SessionState.KeywordSelect);
                return;
            }

            m_HandHoldSeconds = 0f;
            if (m_NoHandSeconds >= config.handLostGuideDelay)
                guide.SetAlert(m_ControllersHeld ? config.msgControllers : config.msgHandLost);
            if (m_NoHandSeconds >= config.handCheckTimeoutSeconds)
                Go(SessionState.Idle);
        }

        void UpdateKeywordSelect()
        {
            if (m_Keyword != null)
            {
                // 선택 효과를 잠깐 보여 준 뒤 넘어간다.
                if (Now - m_KeywordChosenTime >= config.keywordSelectEffectSeconds)
                    Go(SessionState.Drawing);
                return;
            }

            // 한동안 아무것도 집지 않으면 가운데 아이콘 앞에서 핀치 시범을 보여 준다.
            // 처음에는 짧게 기다렸다 바로 보여 준다.
            float keywordDelay = m_DidPinchKeyword ? config.pinchGuideDelaySeconds : config.firstGuideDelaySeconds;
            if (config.enableGestureGuide && hands.AnyHandTracked && Now - m_LastActivityTime >= keywordDelay && keywordSelector.OrbCount > 0)
                gestureGuide.ShowPinch(keywordSelector.GetOrbPosition(keywordSelector.OrbCount / 2) + Vector3.up * 0.09f);
            else
                gestureGuide.Hide();

            UpdateStickyAlert(config.keywordIdleTimeoutSeconds);
            if (Now - m_LastActivityTime >= config.keywordIdleTimeoutSeconds)
                Go(SessionState.Idle);
        }

        void UpdateDrawing()
        {
            UpdateDrawingGuide();
            UpdateStickyAlert(config.drawingIdleTimeoutSeconds);
            if (Now - m_LastActivityTime >= config.drawingIdleTimeoutSeconds)
                Go(SessionState.Idle);
        }

        // 별 잇기에서의 시범: 아직 하나도 못 이었으면 핀치를, 충분히 잇고도 완성하지 않으면 양손 모으기를 보여 준다.
        // 별 잇기 튜토리얼. 체험자가 막 해야 할 동작 하나만 반투명 시범 손으로 보여 준다.
        //  1) 아직 별이 없으면: 정면 별을 집는 시범(처음에는 1.5초 만에)
        //  2) 별이 하나뿐이면: 그 별에서 옆 별로 끌어서 잇는 시범
        //  3) 별 두 개를 처음 이었을 때: 왼손으로 살짝 집어 취소하는 시범을 한 번 짧게
        //  4) 완성할 수 있으면: '완성' 별을 집는 시범(완성 별을 껐으면 양손 모으기)
        void UpdateDrawingGuide()
        {
            if (!config.enableGestureGuide || !hands.AnyHandTracked)
            {
                gestureGuide.Hide();
                return;
            }

            float idle = Now - m_LastActivityTime;
            float firstDelay = config.firstGuideDelaySeconds;

            if (Now < m_UndoDemoUntil && config.undoGesture == UndoGestureType.LeftPinch)
            {
                gestureGuide.ShowLeftTap(m_AnchorPosition + m_AnchorRotation * new Vector3(-0.2f, -0.18f, config.ActiveStarZone.distance * 0.8f));
                return;
            }
            if (config.undoGesture == UndoGestureType.Fist)
            {
                // 주먹 시범: 별 두 개를 처음 이으면 오른손 주먹(지우기), 네 개를 처음 이으면 왼손 주먹(돌아가기).
                // 시범 손은 방금 이은 별 옆(보고 있는 곳)에 둔다. 낮은 곳에 두면 별을 올려다보는 동안 시야 밖이다.
                // 손을 움직여 다음 별로 가는 중에는 끼어들지 않고, 잠깐 멈췄을 때만 보여 준다.
                bool paused = idle >= 0.8f;
                if (Now < m_UndoDemoUntil && paused)
                {
                    gestureGuide.ShowFistUndo(NearLastStar(0.07f));
                    return;
                }
                if (Now < m_BackDemoUntil && Now >= m_UndoDemoUntil && paused)
                {
                    gestureGuide.ShowFistBack(NearLastStar(-0.07f));
                    return;
                }
            }

            if (m_StarCount == 0)
            {
                if (idle >= (drawer.SelectedIndices.Count > 0 ? config.pinchGuideDelaySeconds : firstDelay))
                {
                    int star = starField.FindNearest(ZonePoint(config.ActiveStarZone.elevationMin + 8f), 2f);
                    if (star >= 0)
                    {
                        gestureGuide.ShowPinch(starField.GetWorldPosition(star));
                        return;
                    }
                }
            }
            else if (m_StarCount < config.minStars)
            {
                // 별이 하나뿐이고 잠시 멈춰 있으면 옆 별로 끌어서 잇는 법을 보여 준다(한 번 끌어서 이었으면 늦게).
                float delay = m_DidDrag ? config.pinchGuideDelaySeconds : 3f;
                if (m_StarCount == 1 && idle >= delay)
                {
                    IList<int> selected = drawer.SelectedIndices;
                    int last = selected.Count > 0 ? selected[selected.Count - 1] : -1;
                    int next = NearestUnselectedStar(last);
                    if (last >= 0 && next >= 0)
                    {
                        gestureGuide.ShowDrag(starField.GetWorldPosition(last), starField.GetWorldPosition(next));
                        return;
                    }
                }
                else if (idle >= config.pinchGuideDelaySeconds)
                {
                    int next = NearestUnselectedStar(drawer.SelectedIndices.Count > 0 ? drawer.SelectedIndices[drawer.SelectedIndices.Count - 1] : -1);
                    if (next >= 0)
                    {
                        gestureGuide.ShowPinch(starField.GetWorldPosition(next));
                        return;
                    }
                }
            }
            else if (Now - m_LastStarTime >= config.finishGuideDelaySeconds && idle >= 2f)
            {
                if (config.enableFinishButton)
                {
                    gestureGuide.ShowPinch(finishButton.Position);
                    guide.SetHint(config.msgFinishGuide);
                }
                else
                {
                    // 시범은 체험자 가까이 낮은 곳에서 보여 준다.
                    gestureGuide.ShowHandsTogether(m_AnchorPosition + m_AnchorRotation * new Vector3(0f, -0.22f, config.ActiveStarZone.distance * 0.75f));
                }
                return;
            }
            gestureGuide.Hide();
        }

        // 마지막으로 이은 별에서 옆으로 side(m, 오른쪽 +)만큼, 조금 위·체험자 쪽(손과 이름표가 아래의 안내 자막과 겹치지 않게). 별이 없으면 정면 별 구역.
        Vector3 NearLastStar(float side)
        {
            IList<int> selected = drawer.SelectedIndices;
            Vector3 star = selected.Count > 0 ? starField.GetWorldPosition(selected[selected.Count - 1]) : ZonePoint(config.ActiveStarZone.elevationMin + 8f);
            Vector3 toHead = (head.position - star).normalized;
            return star + m_AnchorRotation * Vector3.right * side + Vector3.up * 0.05f + toHead * 0.04f;
        }

        // from 별에서 가장 가까운, 아직 잇지 않은 별. from이 없으면 정면 아래쪽 별.
        int NearestUnselectedStar(int from)
        {
            Vector3 origin = from >= 0 ? starField.GetWorldPosition(from) : ZonePoint(config.ActiveStarZone.elevationMin + 8f);
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < starField.Count; i++)
            {
                if (i == from || starField.IsSelected(i))
                    continue;
                float distance = Vector3.Distance(origin, starField.GetWorldPosition(i));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }

        // 체험자 정면에서 주어진 고도(도)에 있는 별 구역 위의 한 점
        Vector3 ZonePoint(float elevation)
        {
            Vector3 direction = Quaternion.Euler(-elevation, 0f, 0f) * Vector3.forward;
            return m_AnchorPosition + m_AnchorRotation * direction * config.ActiveStarZone.distance;
        }

        // 별을 충분히 이었으면 '완성' 별을 띄우고, 모자라면 숨긴다.
        void UpdateFinishButton()
        {
            if (config.enableFinishButton && State == SessionState.Drawing && m_StarCount >= config.minStars)
                finishButton.Show(ZonePoint(config.ActiveStarZone.elevationMin - config.finishButtonDrop), m_AnchorRotation);
            else
                finishButton.Hide();
        }

        string FinishHint()
        {
            return config.enableFinishButton ? config.msgDrawingHintCanFinish : config.msgDrawingHintHandsOnly;
        }

        void UpdateCapture()
        {
            // 자동 단계. 캡처에 실패하면 AI를 건너뛰고 폴백 이야기로 결과 화면에 간다(F-10).
            bool ok = false;
            try
            {
                ReleaseCapture();
                System.Collections.Generic.List<Vector2> projected = starField.GetProjectedPoints(drawer.SelectedIndices);
                m_Shape = SharedSky.NormalizePoints(projected, 24);
                ok = capture.TryCapture(projected, out m_CaptureJpeg, out m_CaptureTexture);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Constellation] 캡처 실패: " + e.Message);
            }

            if (ok)
            {
                Go(SessionState.AiRequest);
            }
            else
            {
                UseFallback();
                Go(SessionState.Result);
            }
        }

        void UpdateAiRequest()
        {
            // AiClient가 10초에 끊지만, 만약을 위해 여기서도 한 번 더 지켜본다.
            if (!m_AiDone && StateSeconds > config.aiTimeoutSeconds + 2f)
            {
                aiClient.Cancel();
                UseFallback();
                m_AiDone = true;
            }

            if (m_AiDone && StateSeconds >= config.aiMinWaitSeconds)
                Go(SessionState.Result);
        }

        void UpdateResult()
        {
            if (!config.enableRedoChoice)
            {
                if (StateSeconds >= config.resultSeconds)
                    Go(SessionState.Card);
                return;
            }

            // 이야기가 다 나타나고 낭독도 끝난 뒤에 '남기기 / 다시 만들기'를 띄운다.
            // 낭독이 없거나 실패했으면 글자가 다 나온 뒤에 띄운다. 낭독이 너무 길어지면 기다리지 않는다.
            if (!m_ChoiceShown)
            {
                if (narration.IsBusy)
                    m_NarrationHeard = true;
                float revealed = StoryReadSeconds(m_ResultStory, m_NarrationHeard);
                if (narration.IsBusy || StateSeconds < ResultView.StoryDelaySeconds + 0.5f)
                    m_NarrationQuietSince = -1f;
                else if (m_NarrationQuietSince < 0f)
                    m_NarrationQuietSince = Now;
                bool narrationDone = m_NarrationQuietSince >= 0f && Now - m_NarrationQuietSince >= 0.8f;
                bool waitedTooLong = StateSeconds >= revealed + config.choiceWaitForNarrationSeconds;
                if (StateSeconds >= revealed && (narrationDone || waitedTooLong))
                    ShowChoice();
                return;
            }

            // 왼손 주먹을 쥐고 있으면 '다시 만들기'와 같다는 것을 알려 준다.
            if (gestures.BackHoldProgress > 0.2f)
                guide.SetAlert(config.msgBackHolding);
            else
                guide.ClearAlert();

            // 고르지 않고 있으면 '남기기'를 집는 시범을 보여 준다.
            if (config.enableGestureGuide && hands.AnyHandTracked && Now - m_ChoiceShownTime >= 6f && Now - m_LastActivityTime >= 4f)
                gestureGuide.ShowPinch(confirmButton.Position);

            // 고르지 않고 떠났거나 망설이면 '남기기'로 처리한다.
            if (Now - m_ChoiceShownTime >= config.choiceTimeoutSeconds)
                Confirm();
        }

        // 고르기 버튼(남기기/다시 만들기, 진짜 별자리의 마치기/이어 하기)이 놓일 자리
        Vector3 ChoicePoint()
        {
            // 버튼을 보려고 내려다봐도 안내 자막이 버튼 위에 머물게 한다(버튼 고리 반지름과 자막 높이만큼 위).
            guide.SetFloor(config.choiceButtonElevation + 12f);
            return ZonePoint(config.choiceButtonElevation);
        }

        // 이야기를 다 보여 주고 나서 다음으로 넘어가도 되는 시각(초). 낭독을 들었으면 글자가 다 나온 뒤,
        // 못 들었으면 천천히 읽을 시간만큼 기다린다.
        static float StoryReadSeconds(string story, bool heard)
        {
            float revealed = ResultView.RevealSeconds(story) + 0.8f;
            if (heard)
                return revealed;
            float reading = ResultView.StoryDelaySeconds + (story != null ? story.Length : 0) / k_ReadCharsPerSecond;
            return Mathf.Max(revealed, reading);
        }

        bool CanRedo
        {
            get { return config.maxRedoCount <= 0 || m_RedoCount < config.maxRedoCount; }
        }

        void ShowChoice()
        {
            m_ChoiceShown = true;
            m_ChoiceShownTime = Now;
            // 손이 닿는 거리, 결과 글자보다 아래에 둔다. 다시 만들 수 있으면 왼쪽에 '다시 만들기', 오른쪽에 '남기기'.
            // (예전에는 정면 눈높이에 떠서 이름과 이야기를 가렸다.) 이야기는 이미 읽었으므로 흐려서 버튼과 자막이 겹치지 않게 한다.
            resultView.FadeStory();
            Vector3 center = ChoicePoint();
            Vector3 side = m_AnchorRotation * Vector3.right * (config.choiceButtonSpacing * 0.5f);
            if (CanRedo)
            {
                redoButton.Show(center - side, m_AnchorRotation);
                confirmButton.Show(center + side, m_AnchorRotation);
                guide.SetHint(config.msgChoiceHint);
            }
            else
            {
                confirmButton.Show(center, m_AnchorRotation);
                guide.SetHint(config.msgChoiceHintConfirmOnly);
            }
        }

        void OnConfirmPressed()
        {
            if (State == SessionState.RealEnd)
            {
                // 진짜 별자리를 마치고 나만의 별자리로 이어 간다.
                m_LastActivityTime = Now;
                audioManager.PlayKeywordSelect();
                Go(SessionState.KeywordSelect);
                return;
            }
            if (State != SessionState.Result || !m_ChoiceShown)
                return;
            m_LastActivityTime = Now;
            Confirm();
        }

        // 확정: 이때 처음으로 카드와 모두의 하늘에 올린다.
        void Confirm()
        {
            audioManager.PlayKeywordSelect();
            guide.SetHint(string.Empty);
            cardService.Prepare(m_Keyword.id, m_ResultName, m_ResultStory, m_CaptureJpeg, m_Shape);
            Go(SessionState.Card);
        }

        void OnRedoPressed()
        {
            if (State == SessionState.RealEnd)
            {
                audioManager.PlayKeywordSelect();
                Go(SessionState.Idle);
                return;
            }
            if (State != SessionState.Result || !m_ChoiceShown || !CanRedo)
                return;
            m_RedoCount++;
            // 이번 결과는 서버에 올리지 않고 버린다. 별자리 종류부터 다시 고른다.
            ReturnToKeywordSelect();
        }

        // 만들던 별자리(별, 선, 결과)를 버리고 별자리 종류 고르기로 돌아간다. 다시 만들기와 왼손 주먹(돌아가기)이 쓴다.
        void ReturnToKeywordSelect()
        {
            m_LastActivityTime = Now;
            audioManager.PlayUndo();
            narration.Stop();
            aiClient.Cancel();
            resultView.Hide();
            completionEffect.Stop();
            drawer.Clear();
            starField.Clear();
            keywordSky.Hide();
            ReleaseCapture();
            m_Keyword = null;
            m_ResultName = null;
            m_ResultStory = null;
            m_Shape = null;
            m_StarCount = 0;
            guide.ClearAlert();
            Go(SessionState.KeywordSelect);
        }

        // ================================================================ 돌아가기(왼손 주먹)

        // 지금 단계에서 왼손 주먹으로 돌아갈 곳이 있는지
        bool CanGoBack()
        {
            switch (State)
            {
                case SessionState.KeywordSelect:
                    return m_Keyword == null && UseRealMode;
                case SessionState.Drawing:
                    return true;
                case SessionState.Result:
                    return m_ChoiceShown;
                case SessionState.RealSelect:
                    return m_ChoiceId == null;
                case SessionState.RealTrace:
                    return !m_TraceDone;
                default:
                    return false;
            }
        }

        void OnBackRequested()
        {
            if (!CanGoBack())
                return;
            if (config.logStateChanges)
                Debug.Log("[Constellation] 왼손 주먹: " + State + "에서 돌아갑니다");
            switch (State)
            {
                case SessionState.KeywordSelect:
                case SessionState.RealSelect:
                    m_LastActivityTime = Now;
                    audioManager.PlayUndo();
                    Go(SessionState.ModeSelect);
                    break;
                case SessionState.Drawing:
                case SessionState.Result:
                    ReturnToKeywordSelect();
                    break;
                case SessionState.RealTrace:
                    m_LastActivityTime = Now;
                    audioManager.PlayUndo();
                    drawer.Clear();
                    starField.Clear();
                    if (realFigures != null)
                        realFigures.SetFoundLevel(1f);
                    Go(SessionState.RealSelect);
                    break;
            }
        }

        void UpdateCard()
        {
            if (UseAscend)
            {
                UpdateAscend();
                return;
            }

            // 카드 생성이나 업로드에 실패하면 카드 없이 끝낸다.
            if (cardService.HasFailed)
            {
                Go(SessionState.Idle);
                return;
            }

            if (cardService.IsReady && !m_CardQrShown)
            {
                m_CardQrShown = true;
                m_CardReadyTime = Now;
            }

            if (m_CardQrShown && Now - m_CardReadyTime >= config.cardSeconds)
                Go(SessionState.Idle);
        }

        // 손 인식 실패와 무입력 안내. 상황이 풀리면 사라진다(F-15).
        // ================================================================ 하늘에 올리기

        bool UseAscend
        {
            get { return config.enableSkyAscend && skyAscend != null && !config.showQrInHeadset; }
        }

        // '남기기' 직후: 결과 글자를 치우고, 이은 별자리를 그 자리에서 띄워 번호를 기다린다.
        void BeginAscend()
        {
            m_AscendLaunched = false;
            m_AscendNumber = 0;
            m_FinalShown = false;
            m_AddedToSky = false;
            resultView.Hide();
            guide.SetHint(config.msgAscending);

            List<Vector3> points = new List<Vector3>();
            int count = Mathf.Min(drawer.SelectedIndices.Count, m_Shape != null ? m_Shape.Count : 0);
            for (int i = 0; i < count; i++)
                points.Add(starField.GetWorldPosition(drawer.SelectedIndices[i]));
            Color color = m_Keyword != null ? m_Keyword.color : config.lineColor;
            if (points.Count >= 2)
                skyAscend.Begin(points, head.position, color);

            // 날아가는 별자리가 대신 보이므로 원래의 별과 선은 치운다.
            completionEffect.Stop();
            drawer.Clear();
            starField.Clear();
        }

        void UpdateAscend()
        {
            if (!m_AscendLaunched)
            {
                // 업로드가 끝나 번호를 알면(또는 너무 오래 걸리면) 날려 보낸다.
                if (cardService.IsSettled || StateSeconds >= config.ascendWaitMaxSeconds)
                    LaunchAscend();
                return;
            }

            if (!m_FinalShown && (!skyAscend.IsActive || skyAscend.HasArrived))
                ShowFinal();

            if (m_FinalShown && Now - m_FinalShownTime >= config.cardSeconds)
                Go(SessionState.Idle);
        }

        void LaunchAscend()
        {
            m_AscendLaunched = true;
            m_AscendNumber = cardService.IsReady ? cardService.CardNumber : 0;
            if (!skyAscend.IsActive || m_Shape == null)
                return;

            // 이 별자리의 하늘 자리가 체험자가 바라보던 쪽 하늘에 오도록 하늘을 돌린 뒤, 그 자리로 날린다.
            int slot = SharedSky.SlotFor(m_AscendNumber, sharedSky.PeekLocalSlot());
            sharedSky.FaceSlot(slot, m_AnchorRotation * Vector3.forward);
            List<Vector3> targets = new List<Vector3>();
            sharedSky.GetWorldPoints(slot, m_Shape, head.position, targets);
            m_AscendTargetCenter = head.position;
            if (targets.Count > 0)
            {
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < targets.Count; i++)
                    sum += targets[i];
                m_AscendTargetCenter = sum / targets.Count;
            }
            skyAscend.FlyTo(targets, SharedSky.LineAngle, SharedSky.StarAngle);
            audioManager.PlayComplete();
        }

        void OnAscendArrived()
        {
            if (State == SessionState.RealFly)
            {
                OnRealArrived();
                return;
            }
            if (State != SessionState.Card || m_AddedToSky || m_Keyword == null)
                return;
            sharedSky.AddArrived(m_AscendNumber, m_ResultName, m_Keyword.id, m_Shape);
            m_AddedToSky = true;
            audioManager.PlayEngraveNote(7);
        }

        // 마지막 화면: 그림·번호·이름과 '내 별자리 찾기' 주소. 주소와 이름을 한 번 읽어 준다.
        void ShowFinal()
        {
            m_FinalShown = true;
            m_FinalShownTime = Now;
            if (!m_AddedToSky && m_Keyword != null)
            {
                sharedSky.AddArrived(m_AscendNumber, m_ResultName, m_Keyword.id, m_Shape);
                m_AddedToSky = true;
            }

            string name = m_ResultName ?? string.Empty;
            bool uploaded = cardService.IsReady;
            // 이름·번호·주소는 마지막 화면 안에 있으므로, 시선 아래의 자막은 비워 화면과 겹치지 않게 한다.
            guide.SetHint(string.Empty);
            // 별자리가 도착했을 때 보고 있던 쪽에 띄운다. 너무 높거나 낮으면 읽기 편한 높이로 맞춘다.
            Vector3 look = head.forward;
            Vector3 flat = new Vector3(look.x, 0f, look.z);
            if (flat.sqrMagnitude < 0.0001f)
                flat = m_AnchorRotation * Vector3.forward;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg, -10f, 35f);
            Quaternion panelRotation = Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(-pitch, 0f, 0f);
            cardService.Show(head.position, panelRotation, m_CaptureTexture, m_ResultName, m_ResultStory);
            m_FinalPanelPosition = head.position + panelRotation * Vector3.forward * config.cardDistance;
            if (uploaded && config.narrateFindAddress)
                narration.Play(string.Format(config.msgFindNarration, name, KoreanText.SubjectParticle(name), config.findAddressSpoken), 0.8f);
        }

        // ================================================================ 안내(자막 밝기, 화살표, 음성)

        void UpdateGuidance()
        {
            guide.SetLastActivity(m_LastActivityTime);

            // 별을 잇는 동안에는 글자를 흐리게, 집고 있을 때는 더 흐리게 한다.
            float dim = 1f;
            if (State == SessionState.Drawing || State == SessionState.RealTrace)
            {
                bool pinching = hands.Left.isPinching || hands.Right.isPinching;
                dim = config.guideDimWhileDrawing * (pinching ? 0.6f : 1f);
            }
            guide.SetDim(dim);

            if (edgeArrow != null)
                edgeArrow.SetTarget(ArrowTarget());
            UpdateVoice();
        }

        // 지금 봐야 할 것. 시야 밖에 있으면 화살표가 그쪽을 가리킨다.
        Vector3? ArrowTarget()
        {
            switch (State)
            {
                case SessionState.KeywordSelect:
                    if (m_Keyword == null && keywordSelector.OrbCount > 0)
                        return keywordSelector.GetOrbPosition(keywordSelector.OrbCount / 2);
                    return null;
                case SessionState.Result:
                    if (m_ChoiceShown)
                        return confirmButton.Position;
                    return null;
                case SessionState.ModeSelect:
                case SessionState.RealSelect:
                    if (m_ChoiceId == null && choiceSelector.OrbCount > 0)
                        return choiceSelector.GetOrbPosition(choiceSelector.OrbCount / 2);
                    return null;
                case SessionState.RealTrace:
                    if (!m_TraceDone && starField.PreferredIndex >= 0 && starField.PreferredIndex < starField.Count)
                        return starField.GetWorldPosition(starField.PreferredIndex);
                    return null;
                case SessionState.RealFly:
                    return m_RealSkyCenter;
                case SessionState.RealEnd:
                    return confirmButton.Position;
                case SessionState.Card:
                    if (UseAscend && m_AscendLaunched && skyAscend.IsFlying)
                        return m_AscendTargetCenter;
                    if (m_FinalShown)
                        return m_FinalPanelPosition;
                    return null;
                default:
                    return null;
            }
        }

        // 막혔을 때 한 번만 짧게 말해 준다(체험 한 번에 문장마다 한 번). 이야기를 읽는 중에는 말하지 않는다.
        void UpdateVoice()
        {
            if (voicePrompts == null || !config.enableVoicePrompts || narration.IsBusy || voicePrompts.IsPlaying)
                return;
            float idle = Now - m_LastActivityTime;
            float delay = config.voicePromptDelay;
            string text = null;
            switch (State)
            {
                case SessionState.KeywordSelect:
                    if (m_Keyword == null && idle >= delay)
                        text = config.msgVoiceKeyword;
                    break;
                case SessionState.ModeSelect:
                case SessionState.RealSelect:
                    if (m_ChoiceId == null && idle >= delay)
                        text = config.msgVoiceKeyword;
                    break;
                case SessionState.RealTrace:
                    if (!m_TraceDone && idle >= delay)
                        text = config.msgVoiceRealTrace;
                    break;
                case SessionState.RealFly:
                    if (skyAscend.IsFlying && Vector3.Angle(head.forward, m_RealSkyCenter - head.position) > 35f)
                        text = config.msgVoiceLookUp;
                    break;
                case SessionState.Drawing:
                    if (idle >= delay)
                        text = drawer.Count == 0 ? config.msgVoiceFirstStar : drawer.Count >= config.minStars ? config.msgVoiceFinish : null;
                    break;
                case SessionState.Result:
                    if (m_ChoiceShown && Now - m_ChoiceShownTime >= delay && idle >= delay)
                        text = config.msgVoiceChoice;
                    break;
                case SessionState.Card:
                    // 별자리가 높은 하늘로 날아가는데 고개를 들지 않았을 때
                    if (UseAscend && m_AscendLaunched && skyAscend.IsFlying && head.forward.y < 0.35f)
                        text = config.msgVoiceLookUp;
                    break;
            }
            if (text != null && !m_VoiceSaid.Contains(text) && voicePrompts.Play(text))
                m_VoiceSaid.Add(text);
        }

        // ================================================================ 진짜 별자리

        void EnterModeSelect()
        {
            m_ChoiceId = null;
            guide.SetElevation(config.guideElevation);
            guide.SetTitle(config.msgModeQuestion);
            guide.SetHint(config.msgKeywordHint);
            KeywordDefinition own = new KeywordDefinition { id = "mode_own", label = config.msgModeOwn, color = config.modeOwnColor };
            KeywordDefinition real = new KeywordDefinition { id = "mode_real", label = config.msgModeReal, color = config.modeRealColor };
            choiceSelector.SetItems(new[] { own, real }, null, config.modeSpacing);
            choiceSelector.Show(m_AnchorPosition, m_AnchorRotation);
        }

        // 오늘 저녁 떠 있는 별자리 중에서, 최근에 나온 것은 피해서 고른다(같은 사람이 다시 와도 다른 별자리를 만나게).
        void EnterRealSelect()
        {
            m_ChoiceId = null;
            m_Real = null;
            m_RealChoices.Clear();
            List<RealConstellation> visible = Sky.Visible(config.realMinAltitude);
            if (visible.Count == 0)
            {
                Go(SessionState.KeywordSelect);
                return;
            }
            string recent = PlayerPrefs.GetString("constellation_real_recent", string.Empty);
            List<RealConstellation> fresh = new List<RealConstellation>();
            List<RealConstellation> seen = new List<RealConstellation>();
            for (int i = 0; i < visible.Count; i++)
                (recent.Contains("|" + visible[i].id + "|") ? seen : fresh).Add(visible[i]);
            Shuffle(fresh);
            Shuffle(seen);
            int want = Mathf.Clamp(config.realChoiceCount, 1, 5);
            for (int i = 0; i < fresh.Count && m_RealChoices.Count < want; i++)
                m_RealChoices.Add(fresh[i]);
            for (int i = 0; i < seen.Count && m_RealChoices.Count < want; i++)
                m_RealChoices.Add(seen[i]);

            // 최근 목록: 이번에 보여 준 것을 앞에 두고 최대 9개만 기억한다.
            List<string> ids = new List<string>();
            for (int i = 0; i < m_RealChoices.Count; i++)
                ids.Add(m_RealChoices[i].id);
            foreach (string id in recent.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!ids.Contains(id) && ids.Count < 9)
                    ids.Add(id);
            }
            PlayerPrefs.SetString("constellation_real_recent", "|" + string.Join("|", ids.ToArray()) + "|");
            PlayerPrefs.Save();

            KeywordDefinition[] items = new KeywordDefinition[m_RealChoices.Count];
            Texture2D[] icons = new Texture2D[m_RealChoices.Count];
            for (int i = 0; i < m_RealChoices.Count; i++)
            {
                RealConstellation c = m_RealChoices[i];
                string second = (string.IsNullOrEmpty(c.sub) ? string.Empty : c.sub + " · ") + Sky.CompassWord(c) + " 하늘";
                items[i] = new KeywordDefinition { id = c.id, label = c.name + "\n<size=70%>" + second + "</size>", color = config.realFigureColor };
                icons[i] = IconPainter.GetShape(c.id, ShapeIconPoints(c), c.lines);
            }
            guide.SetTitle(config.msgRealQuestion);
            guide.SetHint(config.msgKeywordHint);
            choiceSelector.SetItems(items, icons, config.keywordSpacing);
            choiceSelector.Show(m_AnchorPosition, m_AnchorRotation);
        }

        static void Shuffle(List<RealConstellation> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                RealConstellation t = list[i];
                list[i] = list[j];
                list[j] = t;
            }
        }

        void OnChoiceSelected(KeywordDefinition item)
        {
            if ((State != SessionState.ModeSelect && State != SessionState.RealSelect) || m_ChoiceId != null || item == null)
                return;
            m_ChoiceId = item.id;
            m_ChoiceTime = Now;
            m_LastActivityTime = Now;
            m_DidPinchKeyword = true;
            gestureGuide.Hide();
            audioManager.PlayKeywordSelect();
            if (State == SessionState.RealSelect)
            {
                for (int i = 0; i < m_RealChoices.Count; i++)
                {
                    if (m_RealChoices[i].id == item.id)
                        m_Real = m_RealChoices[i];
                }
            }
        }

        void UpdateChoice()
        {
            if (m_ChoiceId != null)
            {
                if (Now - m_ChoiceTime >= config.keywordSelectEffectSeconds)
                {
                    if (State == SessionState.ModeSelect)
                        Go(m_ChoiceId == "mode_real" ? SessionState.RealSelect : SessionState.KeywordSelect);
                    else
                        Go(m_Real != null ? SessionState.RealTrace : SessionState.KeywordSelect);
                }
                return;
            }

            float delay = m_DidPinchKeyword ? config.pinchGuideDelaySeconds : config.firstGuideDelaySeconds;
            if (config.enableGestureGuide && hands.AnyHandTracked && Now - m_LastActivityTime >= delay && choiceSelector.OrbCount > 0)
                gestureGuide.ShowPinch(choiceSelector.GetOrbPosition(choiceSelector.OrbCount / 2) + Vector3.up * 0.09f);
            else
                gestureGuide.Hide();

            UpdateStickyAlert(config.keywordIdleTimeoutSeconds);
            if (Now - m_LastActivityTime >= config.keywordIdleTimeoutSeconds)
                Go(SessionState.Idle);
        }

        // 따라 잇기: 오늘 밤 하늘에서 보이는 모양(기울기 포함) 그대로 체험자 앞 별 구역에 크게 띄운다.
        void EnterRealTrace()
        {
            guide.SetElevation(config.guideElevation);
            guide.SetTitle(string.Empty);
            guide.SetHint(config.msgRealTraceHint);
            List<float> sizes;
            List<Vector3> directions = ProjectToZone(m_Real, out sizes);
            starField.SpawnShape(m_AnchorPosition, m_AnchorRotation, directions, sizes, config.realDistractors);
            drawer.Begin();
            gestures.ResetGestures();
            gestures.Detecting = false;
            m_TraceStep = 0;
            m_TraceDone = false;
            SetTraceTarget();
            if (realFigures != null)
                realFigures.SetFoundLevel(0.3f);
        }

        void SetTraceTarget()
        {
            int target = m_Real.trace[m_TraceStep];
            drawer.GuidedTarget = target;
            starField.PreferredIndex = target;
            starField.GuideFromIndex = m_TraceStep > 0 ? m_Real.trace[m_TraceStep - 1] : -1;
        }

        List<Vector3> ProjectToZone(RealConstellation c, out List<float> sizes)
        {
            List<Vector2> angles = new List<Vector2>();
            sizes = new List<float>();
            Vector3 center = Sky.CenterDirection(c);
            Vector3 right = Vector3.Cross(Vector3.up, center);
            right = right.sqrMagnitude < 0.0001f ? Vector3.right : right.normalized;
            Vector3 up = Vector3.Cross(center, right);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < c.StarCount; i++)
            {
                Vector3 d = Sky.Direction(c.Ra(i), c.Dec(i));
                float depth = Mathf.Max(0.05f, Vector3.Dot(d, center));
                Vector2 a = new Vector2(Mathf.Atan(Vector3.Dot(d, right) / depth), Mathf.Atan(Vector3.Dot(d, up) / depth)) * Mathf.Rad2Deg;
                angles.Add(a);
                min = Vector2.Min(min, a);
                max = Vector2.Max(max, a);
                float bright = Mathf.Clamp01((4.5f - c.Magnitude(i)) / 4.5f);
                sizes.Add(Mathf.Lerp(config.starSizeRange.x, config.starSizeRange.y * 1.15f, bright));
            }
            StarZonePreset zone = config.ActiveStarZone;
            float height = Mathf.Max(10f, zone.elevationMax - zone.elevationMin - 6f);
            Vector2 extent = Vector2.Max(max - min, new Vector2(0.5f, 0.5f));
            float scale = Mathf.Min(config.realFigureWidth / extent.x, height / extent.y, 8f);
            Vector2 mid = (min + max) * 0.5f;
            float midElevation = (zone.elevationMin + zone.elevationMax) * 0.5f;
            List<Vector3> result = new List<Vector3>();
            for (int i = 0; i < angles.Count; i++)
            {
                Vector2 a = (angles[i] - mid) * scale;
                result.Add(Quaternion.Euler(-(midElevation + a.y), a.x, 0f) * Vector3.forward);
            }
            return result;
        }

        // 아이콘용: 같은 투영을 0~1로
        List<Vector2> ShapeIconPoints(RealConstellation c)
        {
            List<float> unused;
            List<Vector3> directions = ProjectToZone(c, out unused);
            List<Vector2> points = new List<Vector2>();
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < directions.Count; i++)
            {
                Vector3 d = directions[i];
                float azimuth = Mathf.Atan2(d.x, d.z);
                float elevation = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f));
                Vector2 p = new Vector2(azimuth * Mathf.Cos(elevation), elevation);
                points.Add(p);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            float extent = Mathf.Max(max.x - min.x, max.y - min.y, 0.0001f);
            Vector2 mid = (min + max) * 0.5f;
            for (int i = 0; i < points.Count; i++)
                points[i] = (points[i] - mid) / extent + new Vector2(0.5f, 0.5f);
            return points;
        }

        void OnRealStarAdded()
        {
            m_LastActivityTime = Now;
            m_DidPinchKeyword = true;
            if (m_TraceStep > 0)
                audioManager.PlayLineConnect(m_TraceStep + 1);
            else
                audioManager.PlayStarGrab(1);
            m_TraceStep++;
            if (m_TraceStep < m_Real.trace.Length)
            {
                SetTraceTarget();
                return;
            }
            // 다 이었다: 완성 연출 뒤 실제 자리로 돌려보낸다.
            m_TraceDone = true;
            m_TraceDoneTime = Now;
            drawer.GuidedTarget = -1;
            starField.PreferredIndex = -1;
            starField.GuideFromIndex = -1;
            guide.SetHint(string.Empty);
            gestureGuide.Hide();
            audioManager.PlayComplete();
            completionEffect.Play(drawer.SelectedIndices);
        }

        void OnGuidedWrong(int index)
        {
            if (State != SessionState.RealTrace)
                return;
            m_LastActivityTime = Now;
            guide.FlashAlert(config.msgRealWrong, config.alertSeconds);
        }

        void UpdateRealTrace()
        {
            if (m_TraceDone)
            {
                float effect = config.completionStepSeconds * drawer.SelectedIndices.Count + 1.4f;
                if (Now - m_TraceDoneTime >= effect)
                    Go(SessionState.RealFly);
                return;
            }

            float delay = m_DidPinchKeyword ? config.pinchGuideDelaySeconds : config.firstGuideDelaySeconds;
            if (config.enableGestureGuide && hands.AnyHandTracked && Now - m_LastActivityTime >= delay && starField.PreferredIndex >= 0)
                gestureGuide.ShowPinch(starField.GetWorldPosition(starField.PreferredIndex));
            else
                gestureGuide.Hide();

            UpdateStickyAlert(config.drawingIdleTimeoutSeconds);
            if (Now - m_LastActivityTime >= config.drawingIdleTimeoutSeconds)
                Go(SessionState.Idle);
        }

        // 완성한 별자리를 오늘 밤 하늘의 실제 자리로 날려 보낸다. 그곳에서 진짜 별들과 겹친다.
        void EnterRealFly()
        {
            m_RealArrived = false;
            List<Vector3> points = new List<Vector3>();
            for (int i = 0; i < m_Real.StarCount && i < starField.Count; i++)
                points.Add(starField.GetWorldPosition(i));
            List<Vector3> targets = new List<Vector3>();
            if (realFigures != null)
                realFigures.GetWorldPoints(m_Real, head.position, targets);

            m_RealSkyCenter = head.position + Sky.CenterDirection(m_Real) * 60f;
            m_RealDirection = Sky.CompassWord(m_Real);
            if (skyAscend != null && points.Count >= 2 && targets.Count == points.Count)
            {
                skyAscend.Begin(points, head.position, config.realFigureColor);
                skyAscend.FlyTo(targets, 0.0028f, 0.012f);
            }
            completionEffect.Stop();
            drawer.Clear();
            starField.Clear();

            if (realRecord != null)
                realRecord.Record(m_Real.id, m_RealDirection);
            guide.SetHint(string.Format(config.msgRealFly, m_Real.name, KoreanText.TopicParticle(m_Real.name), m_RealDirection));
            audioManager.PlayComplete();
        }

        void OnRealArrived()
        {
            if (m_RealArrived)
                return;
            m_RealArrived = true;
            m_RealArriveTime = Now;
            audioManager.PlayEngraveNote(7);
            if (realFigures != null)
            {
                realFigures.Highlight(m_Real);
                realFigures.MarkFound(m_Real.id);
            }
        }

        void UpdateRealFly()
        {
            if (!m_RealArrived && (skyAscend == null || !skyAscend.IsActive))
                OnRealArrived();
            if (m_RealArrived && Now - m_RealArriveTime >= config.realLookSeconds)
                Go(SessionState.RealStory);
        }

        Quaternion FacingRotation()
        {
            Vector3 look = head.forward;
            Vector3 flat = new Vector3(look.x, 0f, look.z);
            if (flat.sqrMagnitude < 0.0001f)
                flat = m_AnchorRotation * Vector3.forward;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg, -5f, 30f);
            return Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(-pitch, 0f, 0f);
        }

        // 옛이야기: 결과 화면처럼 이름과 이야기를 띄우고 읽어 준다(미리 쓴 이야기라 AI를 부르지 않는다).
        void EnterRealStory()
        {
            guide.SetHint(string.Empty);
            resultView.Show(m_Real.DisplayName, m_Real.story, head.position, FacingRotation());
            audioManager.PlayResult();
            m_NarrationQuietSince = -1f;
            m_NarrationHeard = false;
            if (voicePrompts != null && voicePrompts.IsReady(m_Real.story))
            {
                voicePrompts.Play(m_Real.story);
            }
            else
            {
                narration.Play(m_Real.story, ResultView.StoryDelaySeconds);
                // 다음 사람을 위해 저장해 둔다.
                if (voicePrompts != null)
                    voicePrompts.Preload(new[] { m_Real.story });
            }
        }

        void UpdateRealStory()
        {
            bool speaking = narration.IsBusy || (voicePrompts != null && voicePrompts.IsPlaying);
            if (speaking)
                m_NarrationHeard = true;
            float revealed = StoryReadSeconds(m_Real.story, m_NarrationHeard);
            if (speaking || StateSeconds < ResultView.StoryDelaySeconds + 0.5f)
                m_NarrationQuietSince = -1f;
            else if (m_NarrationQuietSince < 0f)
                m_NarrationQuietSince = Now;
            bool quiet = m_NarrationQuietSince >= 0f && Now - m_NarrationQuietSince >= 1.2f;
            if (StateSeconds >= revealed && (quiet || StateSeconds >= revealed + config.choiceWaitForNarrationSeconds))
                Go(SessionState.RealEnd);
        }

        // 마지막: 몇 번째로 찾았는지, 휴대폰에서 다시 보는 주소, 나만의 별자리로 이어 하기
        void EnterRealEnd()
        {
            string name = m_Real.name;
            int number = realRecord != null ? realRecord.Number : 0;
            string found = number > 0
                ? string.Format(config.msgRealFound, name, KoreanText.ObjectParticle(name), number)
                : string.Format(config.msgRealFoundNoNumber, name, KoreanText.ObjectParticle(name));
            guide.SetTitle(found);
            guide.SetHint(string.Format(config.msgRealFindCard, config.findAddress, name, KoreanText.ObjectParticle(name)));

            Vector3 center = ChoicePoint();
            Vector3 side = m_AnchorRotation * Vector3.right * (config.choiceButtonSpacing * 0.5f);
            redoButton.SetLabel(config.msgRealDone);
            confirmButton.SetLabel(config.msgRealContinue);
            redoButton.Show(center - side, m_AnchorRotation);
            confirmButton.Show(center + side, m_AnchorRotation);
            if (config.narrateFindAddress)
                narration.Play(string.Format(config.msgRealFindNarration, config.findAddressSpoken), 0.5f);
        }

        void UpdateRealEnd()
        {
            if (config.enableGestureGuide && hands.AnyHandTracked && StateSeconds >= 6f && Now - m_LastActivityTime >= 4f)
                gestureGuide.ShowPinch(confirmButton.Position);
            if (StateSeconds >= config.realEndSeconds && Now - m_LastActivityTime >= 4f)
                Go(SessionState.Idle);
        }

        // ================================================================ 무인 운영

        // 헤드셋을 벗고 떠나면 다음 사람이 처음부터 시작하게 한다.
        // 착용 감지(userPresence)를 읽을 수 없는 환경(에디터 등)에서는 쓰고 있는 것으로 본다.
        void UpdatePresence()
        {
            bool present = true;
            InputDevice headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            bool value;
            if (headDevice.isValid && headDevice.TryGetFeatureValue(CommonUsages.userPresence, out value))
                present = value;

            if (present || State == SessionState.Idle)
            {
                m_HeadsetOffSince = -1f;
                return;
            }
            if (m_HeadsetOffSince < 0f)
                m_HeadsetOffSince = Now;
            else if (Now - m_HeadsetOffSince >= config.headsetOffResetSeconds)
                AbandonSession("헤드셋을 벗음");
        }

        // 헤드셋을 벗으면 Quest가 앱을 잠시 멈춘다. 오래 멈췄다 돌아오면 이전 체험은 버린다.
        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                m_PausedAt = Time.realtimeSinceStartup;
                return;
            }
            if (m_PausedAt >= 0f && m_Started && State != SessionState.Idle
                && Time.realtimeSinceStartup - m_PausedAt >= config.headsetOffResetSeconds)
                AbandonSession("앱이 멈췄다 돌아옴");
            m_PausedAt = -1f;
        }

        void AbandonSession(string reason)
        {
            m_HeadsetOffSince = -1f;
            if (config.logStateChanges)
                Debug.Log("[Constellation] 체험을 처음으로 되돌립니다: " + reason);
            Go(SessionState.Idle);
            // 떠난 사람의 체험이므로 인사 대신 바로 다음 사람을 받는다.
            m_IdleReadyTime = 0f;
        }

        // 다른 게임을 하던 컨트롤러를 든 채로 들어오면 손 추적이 켜지지 않는다. 그때는 내려놓으라고 알린다.
        void UpdateControllers()
        {
            if (!config.warnControllers || Now < m_NextControllerCheck)
                return;
            m_NextControllerCheck = Now + 0.5f;
            m_ControllersHeld = false;
            if (hands.AnyHandTracked)
                return;
            m_DeviceBuffer.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.TrackedDevice, m_DeviceBuffer);
            for (int i = 0; i < m_DeviceBuffer.Count; i++)
            {
                InputDevice device = m_DeviceBuffer[i];
                if ((device.characteristics & InputDeviceCharacteristics.HandTracking) != 0)
                    continue;
                bool tracked;
                if (device.isValid && device.TryGetFeatureValue(CommonUsages.isTracked, out tracked) && tracked)
                {
                    m_ControllersHeld = true;
                    return;
                }
            }
        }

        void UpdateStickyAlert(float idleTimeout)
        {
            // 주먹을 쥐고 있는 동안: 계속 쥐면 무슨 일이 일어나는지 알려 준다(실수로 쥐었으면 펴면 된다).
            if (gestures.BackHoldProgress > 0.2f)
                guide.SetAlert(config.msgBackHolding);
            else if (gestures.ClearHoldProgress > 0.25f && drawer.Count > 0)
                guide.SetAlert(config.msgClearHolding);
            else if (m_NoHandSeconds >= config.handLostGuideDelay)
                guide.SetAlert(m_ControllersHeld ? config.msgControllers : config.msgHandLost);
            else if (Now - m_LastActivityTime >= idleTimeout - config.idleWarningLeadSeconds)
                guide.SetAlert(config.msgIdleWarning);
            else
                guide.ClearAlert();
        }

        // ================================================================ 이벤트 처리

        void OnPinchStarted(HandSide side, Vector3 position)
        {
            m_LastActivityTime = Now;
            // 손으로 무언가를 고르는 상태에서만 핀치 소리를 낸다.
            if (State == SessionState.KeywordSelect || State == SessionState.Drawing || State == SessionState.ModeSelect
                || State == SessionState.RealSelect || State == SessionState.RealTrace)
                audioManager.PlayPinch();
        }

        void OnKeywordSelected(KeywordDefinition keyword)
        {
            if (State != SessionState.KeywordSelect || m_Keyword != null || keyword == null)
                return;
            m_Keyword = keyword;
            m_DidPinchKeyword = true;
            gestureGuide.Hide();
            m_KeywordChosenTime = Now;
            m_LastActivityTime = Now;
            guide.SetTitle(keyword.description);
            guide.SetHint(string.Empty);
            guide.ClearAlert();
            // 선택 직후 후보 별을 뿌린다(F-04).
            starField.Spawn(m_AnchorPosition, m_AnchorRotation);
            // 키워드에 맞는 하늘(유성우, 오로라, 반딧불)이 서서히 나타난다.
            keywordSky.Show(keyword.id, m_AnchorPosition, m_AnchorRotation);
            audioManager.PlayKeywordSelect();
        }

        void OnStarAdded(int count)
        {
            if (State == SessionState.RealTrace)
            {
                OnRealStarAdded();
                return;
            }
            if (State != SessionState.Drawing)
                return;
            // 핀치를 놓는 순간 이어졌다면(손이 이미 펴져 있다) 끌어서 이은 것이다. 집는 순간 이어지면 핀치 중이다.
            if (count >= 2 && !hands.Right.isPinching && !hands.Left.isPinching)
                m_DidDrag = true;
            // 별 두 개를 처음 이었을 때 왼손 취소 시범을 한 번 짧게 보여 준다.
            if (count == 2 && !m_ShowedUndoDemo)
            {
                m_ShowedUndoDemo = true;
                // 손을 멈췄을 때만 보여 주므로 창을 조금 넉넉히 둔다.
                m_UndoDemoUntil = Now + config.alertSeconds + 2.5f;
            }
            // 네 개째에는 왼손 주먹으로 종류를 다시 고를 수 있다는 것을 한 번 알려 준다(세 개째는 완성 방법을 알려 주는 때라 겹치지 않게).
            bool showBack = count == config.minStars + 1 && !m_ShowedBackDemo && config.undoGesture == UndoGestureType.Fist;
            if (showBack)
            {
                m_ShowedBackDemo = true;
                // 지우기 시범이 아직 나오는 중이면 그 뒤에 이어서 보여 준다.
                m_BackDemoUntil = Mathf.Max(Now, m_UndoDemoUntil) + config.alertSeconds + 0.5f;
            }
            m_StarCount = count;
            m_LastActivityTime = Now;
            m_LastStarTime = Now;
            UpdateFinishButton();
            guide.SetHint(count >= config.minStars ? FinishHint() : DrawingHint());
            if (count == 2)
                guide.FlashAlert(UndoHint(), config.alertSeconds + 1f);
            else if (showBack)
                guide.FlashAlert(config.msgBackHint, config.alertSeconds + 1f);
            if (count <= 1)
                audioManager.PlayStarGrab(count);
            else
                audioManager.PlayLineConnect(count);
        }

        void OnMaxStarsReached()
        {
            if (State != SessionState.Drawing)
                return;
            guide.FlashAlert(string.Format(config.msgTooManyStars, config.maxStars), config.alertSeconds);
        }

        void OnUndoRequested()
        {
            if (State != SessionState.Drawing)
                return;
            m_LastActivityTime = Now;
            drawer.Undo();
        }

        void OnUndone(int count)
        {
            m_StarCount = count;
            UpdateFinishButton();
            guide.SetHint(count >= config.minStars ? FinishHint() : DrawingHint());
            audioManager.PlayUndo();
        }

        // 왼손을 길게 쥐었다: 이은 선을 모두 지우고 처음부터.
        void OnClearRequested()
        {
            if (State != SessionState.Drawing || drawer.Count == 0)
                return;
            m_LastActivityTime = Now;
            drawer.ClearAll();
            guide.FlashAlert(config.msgCleared, config.alertSeconds);
        }

        string DrawingHint()
        {
            switch (config.undoGesture)
            {
                case UndoGestureType.LeftPinch: return config.msgDrawingHintRightHand;
                case UndoGestureType.Fist: return config.msgDrawingHintAnyHand;
                default: return config.msgDrawingHint;
            }
        }

        void OnHandsTogether()
        {
            TryComplete();
        }

        // '완성' 별을 집었을 때. 양손 모으기와 똑같이 처리한다.
        void OnFinishPressed()
        {
            TryComplete();
        }

        // 핀치했지만 별이 없었다. 연달아 빗나가면 힌트를 띄운다(잡기 반경은 Drawer가 넓혀 준다).
        void OnMissed(int streak)
        {
            if (State != SessionState.Drawing)
                return;
            int every = Mathf.Max(1, config.missHintCount);
            if (streak % every == 0)
                guide.FlashAlert(config.msgMissHint, config.alertSeconds);
        }

        // 완성 판정(F-07): 별이 모자라면 안내만 하고, 충분하면 캡처로 넘어간다.
        void TryComplete()
        {
            if (State != SessionState.Drawing)
                return;
            m_LastActivityTime = Now;
            m_StarCount = drawer.Count;
            if (m_StarCount < config.minStars)
            {
                guide.FlashAlert(config.msgNeedMoreStars, config.alertSeconds);
                return;
            }
            audioManager.PlayComplete();
            // 별이 차례로 번쩍이고 선이 새겨지는 연출. AI를 기다리는 동안 이어진다.
            completionEffect.Play(drawer.SelectedIndices);
            Go(SessionState.Capture);
        }

        void OnCompletionStarReached(int order)
        {
            audioManager.PlayEngraveNote(order + 1);
        }

        string UndoHint()
        {
            switch (config.undoGesture)
            {
                case UndoGestureType.MiddlePinch: return config.msgUndoHintMiddlePinch;
                case UndoGestureType.LeftPinch: return config.msgUndoHintLeftPinch;
                case UndoGestureType.Fist: return config.msgUndoHintFist;
                default: return config.msgUndoHintSwipe;
            }
        }

        void OnAiResult(AiResult result)
        {
            if (State != SessionState.AiRequest || m_AiDone)
                return;
            if (result != null && result.ok)
            {
                m_ResultName = result.name;
                m_ResultStory = result.story;
            }
            else
            {
                // 타임아웃, 오류, 형식 이상은 모두 같은 방식으로 폴백한다. 사용자에게는 알리지 않는다.
                if (config.logStateChanges)
                    Debug.Log("[Constellation] AI 실패, 폴백 사용: " + (result != null ? result.error : "null"));
                UseFallback();
            }
            narration.Prefetch(m_ResultStory);
            m_AiDone = true;
        }

        void UseFallback()
        {
            FallbackStory story = fallback.GetRandom(m_Keyword != null ? m_Keyword.id : null);
            m_ResultName = story.name;
            m_ResultStory = story.story;
        }

        // 어떤 경로로 왔든 결과 화면에는 반드시 이름과 이야기가 있어야 한다(F-10).
        void EnsureResult()
        {
            if (string.IsNullOrEmpty(m_ResultName) || string.IsNullOrEmpty(m_ResultStory))
                UseFallback();
        }

        void ReleaseCapture()
        {
            if (m_CaptureTexture != null)
                Destroy(m_CaptureTexture);
            m_CaptureTexture = null;
            m_CaptureJpeg = null;
        }

        // ================================================================ 보조

        // 체험의 기준점. 이 순간의 머리 위치와 바라보는 방향(수평)으로 정한다.
        void PlaceAnchor()
        {
            Vector3 forward = head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            m_AnchorPosition = head.position;
            m_AnchorRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        // 이전 체험의 값이 다음 체험에 남지 않게 모두 비운다(F-01).
        void ResetSession()
        {
            m_Keyword = null;
            m_KeywordChosenTime = -1f;
            m_ResultName = null;
            m_ResultStory = null;
            m_Shape = null;
            m_HandHoldSeconds = 0f;
            m_StarCount = 0;
            gestures.Detecting = false;
            keywordSelector.Hide();
            keywordSky.Hide();
            gestureGuide.Hide();
            finishButton.Hide();
            confirmButton.Hide();
            redoButton.Hide();
            m_ChoiceShown = false;
            m_RedoCount = 0;
            m_DidPinchKeyword = false;
            m_DidDrag = false;
            m_ShowedUndoDemo = false;
            m_UndoDemoUntil = 0f;
            m_ShowedBackDemo = false;
            m_BackDemoUntil = 0f;
            completionEffect.Stop();
            drawer.Clear();
            starField.Clear();
            m_AiDone = false;
            aiClient.Cancel();
            narration.Stop();
            gatherEffect.Stop();
            ReleaseCapture();
            m_CardQrShown = false;
            m_CardReadyTime = -1f;
            m_AscendLaunched = false;
            m_AscendNumber = 0;
            m_FinalShown = false;
            m_AddedToSky = false;
            if (skyAscend != null)
                skyAscend.Stop();
            m_VoiceSaid.Clear();
            if (voicePrompts != null)
                voicePrompts.Stop();
            m_ChoiceId = null;
            m_Real = null;
            m_RealChoices.Clear();
            m_TraceDone = false;
            m_RealArrived = false;
            if (choiceSelector != null)
                choiceSelector.Hide();
            if (realRecord != null)
                realRecord.Clear();
            if (edgeArrow != null)
                edgeArrow.Clear();
            resultView.Hide();
            cardService.Clear();
            guide.ClearAll();
        }
    }
}
