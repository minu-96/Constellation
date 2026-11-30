#if UNITY_EDITOR || UNITY_STANDALONE
#define CONSTELLATION_PC_SIM
#endif
using System;
using UnityEngine;
#if CONSTELLATION_PC_SIM
using UnityEngine.InputSystem;
#endif

namespace Constellation
{
    /// <summary>
    /// 양손 모으기(F-07)와 되돌리기(F-06), 돌아가기(왼손 주먹) 제스처를 판정해 이벤트로 알린다.
    /// 별 개수 같은 조건은 여기서 보지 않는다. SessionController가 판단한다.
    /// </summary>
    public class GestureDetector : MonoBehaviour
    {
        public event Action HandsTogether;
        public event Action UndoRequested;
        /// <summary>이은 선을 모두 지우라는 요청(LeftPinch: 왼손 핀치를 길게 쥐기).</summary>
        public event Action ClearRequested;

        /// <summary>왼손 주먹을 쥐고 있었다(Fist: 이전 단계로 돌아가기).</summary>
        public event Action BackRequested;

        /// <summary>꺼 두면 아무 제스처도 알리지 않는다. Drawing 상태에서만 켠다.</summary>
        public bool Detecting { get; set; }

        /// <summary>왼손 주먹으로 돌아가기를 받을지. 돌아갈 단계가 있는 상태(종류 고르기, 별 잇기, 결과 고르기 등)에서 켠다.</summary>
        public bool BackEnabled { get; set; }

        ConstellationConfig m_Config;
        HandInput m_Hands;
        Transform m_Head;

        float m_TogetherTime;
        float m_TogetherLostTime;
        // 손을 맞대면 서로 가려 추적이 잠깐 끊기기 쉽다. 이 시간 안의 끊김은 계속 모은 것으로 본다.
        const float k_TogetherLostGrace = 0.5f;
        bool m_TogetherFired;
        float m_UndoReadyTime;
        readonly float[] m_SwipeTravel = new float[2];
        readonly float[] m_SwipeSign = new float[2];
        // 왼손 핀치(LeftPinch): 쥔 시각과 길게 쥐기로 이미 지웠는지
        bool m_LeftHolding;
        float m_LeftHoldStart;
        bool m_LeftClearFired;

        // 주먹(Fist): 오른손을 쥔 시각과 이미 전부 지웠는지, 왼손을 쥔 시각과 이미 돌아갔는지
        bool m_RightFist;
        float m_RightFistStart;
        bool m_RightClearFired;
        bool m_LeftFist;
        float m_LeftFistStart;
        bool m_BackFired;

        /// <summary>전부 지우기(왼손 핀치 또는 오른손 주먹)를 길게 쥐는 중이면 0~1로 얼마나 찼는지. 아니면 0.</summary>
        public float ClearHoldProgress
        {
            get
            {
                if (!Detecting || m_Config == null)
                    return 0f;
                float hold = Mathf.Max(0.1f, m_Config.clearHoldSeconds);
                if (FistMode)
                    return m_RightFist && !m_RightClearFired ? Mathf.Clamp01((Time.unscaledTime - m_RightFistStart) / hold) : 0f;
                if (!m_LeftHolding || m_LeftClearFired)
                    return 0f;
                return Mathf.Clamp01((Time.unscaledTime - m_LeftHoldStart) / hold);
            }
        }

        /// <summary>왼손 주먹으로 돌아가기를 쥐는 중이면 0~1로 얼마나 찼는지. 아니면 0.</summary>
        public float BackHoldProgress
        {
            get
            {
                if (!BackEnabled || !FistMode || !m_LeftFist || m_BackFired)
                    return 0f;
                return Mathf.Clamp01((Time.unscaledTime - m_LeftFistStart) / Mathf.Max(0.1f, m_Config.backHoldSeconds));
            }
        }

        bool FistMode
        {
            get { return m_Config != null && m_Config.undoGesture == UndoGestureType.Fist; }
        }

        public void Init(ConstellationConfig config, HandInput hands, Transform head)
        {
            m_Config = config;
            m_Hands = hands;
            m_Head = head;
            m_Hands.MiddlePinchStarted += OnMiddlePinch;
            m_Hands.PinchStarted += OnPinchStarted;
            m_Hands.PinchEnded += OnPinchEnded;
        }

        void OnDestroy()
        {
            if (m_Hands != null)
            {
                m_Hands.MiddlePinchStarted -= OnMiddlePinch;
                m_Hands.PinchStarted -= OnPinchStarted;
                m_Hands.PinchEnded -= OnPinchEnded;
            }
        }

        /// <summary>진행 중이던 판정을 지운다. 상태가 바뀔 때 부른다.</summary>
        public void ResetGestures()
        {
            m_TogetherTime = 0f;
            // 이미 손을 모은 채 들어왔다면 한 번 떼었다가 다시 모아야 인식한다.
            m_TogetherFired = true;
            m_SwipeTravel[0] = m_SwipeTravel[1] = 0f;
            m_UndoReadyTime = Time.unscaledTime + 0.5f;
            m_LeftHolding = false;
            m_LeftClearFired = false;
            // 이미 쥔 채로 들어왔다면 한 번 폈다가 다시 쥐어야 인식한다(돌아가자마자 또 돌아가지 않게).
            m_RightFist = m_Hands != null && m_Hands.Right.isFist;
            m_RightClearFired = m_RightFist;
            m_LeftFist = m_Hands != null && m_Hands.Left.isFist;
            m_BackFired = m_LeftFist;
        }

        void Update()
        {
            if (m_Config == null)
                return;

            UpdateBack();
            if (!Detecting)
                return;

            UpdateHandsTogether();
            UpdateLeftHold();
            UpdateRightFist();
            if (m_Config.undoGesture == UndoGestureType.PalmSwipe)
            {
                UpdateSwipe(HandSide.Left);
                UpdateSwipe(HandSide.Right);
            }

#if CONSTELLATION_PC_SIM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.zKey.wasPressedThisFrame)
                FireUndo();
            if (keyboard != null && keyboard.xKey.wasPressedThisFrame && ClearRequested != null)
                ClearRequested();
#endif
        }

        void UpdateHandsTogether()
        {
            if (!m_Hands.BothHandsTracked)
            {
                // 모으는 중에 추적이 끊겼으면 잠깐은 이어서 센다.
                m_TogetherLostTime += Time.unscaledDeltaTime;
                if (m_TogetherTime > 0f && !m_TogetherFired && m_TogetherLostTime <= k_TogetherLostGrace)
                    AdvanceTogether();
                else
                    m_TogetherTime = 0f;
                return;
            }
            m_TogetherLostTime = 0f;

            float distance = Vector3.Distance(m_Hands.Left.palm, m_Hands.Right.palm);
            if (m_TogetherFired)
            {
                if (distance > m_Config.handsTogetherReleaseDistance)
                    m_TogetherFired = false;
                return;
            }

            if (distance < m_Config.handsTogetherDistance)
                AdvanceTogether();
            else
                m_TogetherTime = 0f;
        }

        void AdvanceTogether()
        {
            m_TogetherTime += Time.unscaledDeltaTime;
            if (m_TogetherTime < m_Config.handsTogetherHoldSeconds)
                return;
            m_TogetherFired = true;
            m_TogetherTime = 0f;
            if (HandsTogether != null)
                HandsTogether();
        }

        // 손바닥을 편 채 좌우로 빠르게 움직인 거리를 쌓아, 기준을 넘으면 되돌리기로 본다.
        void UpdateSwipe(HandSide side)
        {
            int i = (int)side;
            HandState hand = m_Hands.Get(side);
            if (!hand.isTracked || !hand.isOpen || hand.isPinching || m_Head == null)
            {
                m_SwipeTravel[i] = 0f;
                return;
            }

            Vector3 right = m_Head.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.0001f)
                return;
            right.Normalize();

            float lateral = Vector3.Dot(hand.palmVelocity, right);
            float speed = Mathf.Abs(lateral);
            // 좌우 성분이 주된 움직임일 때만 인정한다(별 사이를 대각선으로 오가는 동작과 구분).
            bool mostlySideways = speed > hand.palmVelocity.magnitude * 0.75f;
            float sign = Mathf.Sign(lateral);

            if (speed >= m_Config.undoSwipeSpeed && mostlySideways)
            {
                if (m_SwipeTravel[i] > 0f && sign != m_SwipeSign[i])
                    m_SwipeTravel[i] = 0f;
                m_SwipeSign[i] = sign;
                m_SwipeTravel[i] += speed * Time.unscaledDeltaTime;
                if (m_SwipeTravel[i] >= m_Config.undoSwipeDistance)
                {
                    m_SwipeTravel[i] = 0f;
                    FireUndo();
                }
            }
            else
            {
                m_SwipeTravel[i] = 0f;
            }
        }

        bool LeftPinchMode
        {
            get { return m_Config != null && m_Config.undoGesture == UndoGestureType.LeftPinch; }
        }

        void OnPinchStarted(HandSide side, Vector3 position)
        {
            if (!Detecting || !LeftPinchMode || side != HandSide.Left)
                return;
            m_LeftHolding = true;
            m_LeftHoldStart = Time.unscaledTime;
            m_LeftClearFired = false;
        }

        // 짧게 쥐었다 놓으면 마지막 선 취소. 길게 쥐어 이미 전부 지웠으면 놓아도 아무 일 없다.
        void OnPinchEnded(HandSide side)
        {
            if (side != HandSide.Left || !m_LeftHolding)
                return;
            m_LeftHolding = false;
            if (!Detecting || !LeftPinchMode || m_LeftClearFired)
                return;
            FireUndo();
        }

        void UpdateLeftHold()
        {
            if (!m_LeftHolding || m_LeftClearFired || !LeftPinchMode)
                return;
            if (!m_Hands.Left.isTracked)
            {
                // 쥔 채로 추적이 끊기면 없던 일로 한다.
                m_LeftHolding = false;
                return;
            }
            if (Time.unscaledTime - m_LeftHoldStart < m_Config.clearHoldSeconds)
                return;
            m_LeftClearFired = true;
            if (ClearRequested != null)
                ClearRequested();
        }

        // 오른손 주먹: 잠깐 쥐었다 펴면 마지막 별을 지우고, 계속 쥐고 있으면 전부 지운다(지운 뒤 펴도 아무 일 없다).
        void UpdateRightFist()
        {
            if (!FistMode)
                return;
            HandState right = m_Hands.Right;
            bool fist = right.isTracked && right.isFist;
            if (fist && !m_RightFist)
            {
                m_RightFist = true;
                m_RightFistStart = Time.unscaledTime;
                m_RightClearFired = false;
                return;
            }
            if (!m_RightFist)
                return;
            float held = Time.unscaledTime - m_RightFistStart;
            if (fist)
            {
                if (!m_RightClearFired && held >= m_Config.clearHoldSeconds)
                {
                    m_RightClearFired = true;
                    if (ClearRequested != null)
                        ClearRequested();
                }
                return;
            }
            // 폈다. 쥔 채로 추적이 끊긴 것은 편 것으로 보지 않는다.
            m_RightFist = false;
            if (right.isTracked && !m_RightClearFired && held >= m_Config.fistUndoMinSeconds)
                FireUndo();
        }

        // 왼손 주먹: 쥐고 있으면 이전 단계로 돌아간다. 한 번 돌아가면 손을 폈다가 다시 쥐어야 또 돌아간다.
        void UpdateBack()
        {
            HandState left = m_Hands.Left;
            bool fist = FistMode && left.isTracked && left.isFist;
            if (!fist)
            {
                m_LeftFist = false;
                m_BackFired = false;
                return;
            }
            if (!m_LeftFist)
            {
                m_LeftFist = true;
                m_LeftFistStart = Time.unscaledTime;
            }
            if (!BackEnabled)
            {
                // 돌아갈 수 없는 동안 쥔 시간은 세지 않는다(켜지자마자 돌아가지 않게).
                m_LeftFistStart = Time.unscaledTime;
                return;
            }
            if (m_BackFired)
                return;
            if (Time.unscaledTime - m_LeftFistStart < m_Config.backHoldSeconds)
                return;
            m_BackFired = true;
            if (BackRequested != null)
                BackRequested();
        }

        void OnMiddlePinch(HandSide side)
        {
            if (m_Config == null || !Detecting || m_Config.undoGesture != UndoGestureType.MiddlePinch)
                return;
            FireUndo();
        }

        void FireUndo()
        {
            if (Time.unscaledTime < m_UndoReadyTime)
                return;
            // 왼손 탭은 실수로 두 번 나기 어려우므로 짧게 쉰다(연달아 여러 선을 지울 수 있게).
            m_UndoReadyTime = Time.unscaledTime + (LeftPinchMode || FistMode ? 0.25f : m_Config.undoCooldownSeconds);
            if (UndoRequested != null)
                UndoRequested();
        }
    }
}
