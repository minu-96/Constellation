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
        // 튜토리얼: 이번 체험에서 이미 해낸 동작(해낸 동작은 시범을 늦게 보여 준다)
        bool m_DidPinchKeyword;
        bool m_DidDrag;
        bool m_ShowedUndoDemo;
        float m_UndoDemoUntil;
        float m_ChoiceShownTime;
        int m_RedoCount;
        bool m_CardQrShown;
        float m_CardReadyTime;
        // 하늘에 올리기: 날려 보냈는지, 마지막 화면을 띄웠는지, 모두의 하늘에 더했는지
        bool m_AscendLaunched;
        int m_AscendNumber;
        bool m_FinalShown;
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

        // ---- 타이머
        float m_StateEnterTime;
        float m_LastActivityTime;
        float m_LastStarTime;
        float m_NoHandSeconds;
        float m_HandHoldSeconds;
        float m_KeywordChosenTime = -1f;
        float m_IdleReadyTime;
        bool m_SawNoHandsSinceEnd = true;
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
            if (skyAscend != null)
                skyAscend.Arrived += OnAscendArrived;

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
            }
            if (skyAscend != null)
                skyAscend.Arrived -= OnAscendArrived;
            ReleaseCapture();
        }

        // ================================================================ 상태 전환

        void Go(SessionState next)
        {
            SessionState previous = State;
            Exit(previous);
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
                    return AudioScene.Drawing;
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
                    // 대기 화면으로 돌아올 때마다 모두의 하늘을 새로 받아 온다.
                    sharedSky.Refresh();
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
                    m_SawNoHandsSinceEnd = false;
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
            }
        }

        void UpdateIdle()
        {
            if (!hands.AnyHandTracked)
                m_SawNoHandsSinceEnd = true;

            if (Now < m_IdleReadyTime)
                return;
            guide.SetHint(m_ControllersHeld && !hands.AnyHandTracked ? config.msgControllers : config.msgIdle);

            // 직전 체험자가 손을 내린 적이 있거나, 충분히 시간이 지났을 때만 새 체험을 받는다.
            bool ready = m_SawNoHandsSinceEnd || Now > m_IdleReadyTime + config.endCooldownSeconds * 2f;
            if (ready && hands.AnyHandTracked)
                Go(SessionState.HandCheck);
        }

        void UpdateHandCheck()
        {
            if (hands.AnyHandTracked)
            {
                guide.ClearAlert();
                m_HandHoldSeconds += Time.unscaledDeltaTime;
                if (m_HandHoldSeconds >= config.handCheckHoldSeconds)
                    Go(SessionState.KeywordSelect);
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
                float revealed = ResultView.RevealSeconds(m_ResultStory) + 0.8f;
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

            // 고르지 않고 있으면 '남기기'를 집는 시범을 보여 준다.
            if (config.enableGestureGuide && hands.AnyHandTracked && Now - m_ChoiceShownTime >= 6f && Now - m_LastActivityTime >= 4f)
                gestureGuide.ShowPinch(confirmButton.Position);

            // 고르지 않고 떠났거나 망설이면 '남기기'로 처리한다.
            if (Now - m_ChoiceShownTime >= config.choiceTimeoutSeconds)
                Confirm();
        }

        bool CanRedo
        {
            get { return m_RedoCount < config.maxRedoCount; }
        }

        void ShowChoice()
        {
            m_ChoiceShown = true;
            m_ChoiceShownTime = Now;
            // 손이 닿는 거리, 완성 별이 있던 높이에 둔다. 다시 만들 수 있으면 왼쪽에 '다시 만들기', 오른쪽에 '남기기'.
            Vector3 center = ZonePoint(config.ActiveStarZone.elevationMin - config.finishButtonDrop);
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
            if (State != SessionState.Result || !m_ChoiceShown || !CanRedo)
                return;
            m_LastActivityTime = Now;
            m_RedoCount++;
            audioManager.PlayUndo();

            // 이번 결과는 서버에 올리지 않고 버린다. 같은 키워드로 새 별을 뿌려 다시 잇는다.
            narration.Stop();
            aiClient.Cancel();
            resultView.Hide();
            completionEffect.Stop();
            drawer.Clear();
            ReleaseCapture();
            m_ResultName = null;
            m_ResultStory = null;
            m_Shape = null;
            m_StarCount = 0;
            starField.Spawn(m_AnchorPosition, m_AnchorRotation);
            guide.ClearAlert();
            Go(SessionState.Drawing);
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
            if (State == SessionState.Drawing)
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
            m_SawNoHandsSinceEnd = true;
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
            if (m_NoHandSeconds >= config.handLostGuideDelay)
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
            if (State == SessionState.KeywordSelect || State == SessionState.Drawing)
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
            if (State != SessionState.Drawing)
                return;
            // 핀치를 놓는 순간 이어졌다면(손이 이미 펴져 있다) 끌어서 이은 것이다. 집는 순간 이어지면 핀치 중이다.
            if (count >= 2 && !hands.Right.isPinching && !hands.Left.isPinching)
                m_DidDrag = true;
            // 별 두 개를 처음 이었을 때 왼손 취소 시범을 한 번 짧게 보여 준다.
            if (count == 2 && !m_ShowedUndoDemo)
            {
                m_ShowedUndoDemo = true;
                m_UndoDemoUntil = Now + config.alertSeconds + 0.5f;
            }
            m_StarCount = count;
            m_LastActivityTime = Now;
            m_LastStarTime = Now;
            UpdateFinishButton();
            guide.SetHint(count >= config.minStars ? FinishHint() : DrawingHint());
            if (count == 2)
                guide.FlashAlert(UndoHint(), config.alertSeconds + 1f);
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
            return config.undoGesture == UndoGestureType.LeftPinch ? config.msgDrawingHintRightHand : config.msgDrawingHint;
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
            if (edgeArrow != null)
                edgeArrow.Clear();
            resultView.Hide();
            cardService.Clear();
            guide.ClearAll();
        }
    }
}
