#if UNITY_EDITOR || UNITY_STANDALONE
#define CONSTELLATION_PC_SIM
#endif
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
#if CONSTELLATION_PC_SIM
using UnityEngine.InputSystem;
#endif

namespace Constellation
{
    public enum HandSide
    {
        Left = 0,
        Right = 1
    }

    /// <summary>한 손의 현재 상태. 좌표는 모두 월드 기준이다.</summary>
    public class HandState
    {
        public const int JointCount = 26;

        public bool isTracked;
        public bool isPinching;
        public bool isMiddlePinching;
        /// <summary>손가락 네 개 중 세 개 이상을 편 상태</summary>
        public bool isOpen;
        /// <summary>주먹을 쥔 상태(검지·중지·약지를 손바닥까지 굽힘). 주먹일 때는 핀치로 치지 않는다.</summary>
        public bool isFist;
        public Vector3 thumbTip;
        public Vector3 indexTip;
        public Vector3 middleTip;
        public Vector3 palm;
        public Vector3 wrist;
        /// <summary>엄지와 검지 끝의 가운데. 별을 잡는 위치로 쓴다.</summary>
        public Vector3 pinchPoint;
        public Vector3 palmVelocity;
        /// <summary>XRHandJointID 순서(Wrist=0 … LittleTip=25)의 관절 위치</summary>
        public readonly Vector3[] joints = new Vector3[JointCount];
        public readonly bool[] jointValid = new bool[JointCount];

        internal Vector3 lastPalm;
        internal bool hadPalm;

        internal void ClearTracking()
        {
            isTracked = false;
            isPinching = false;
            isMiddlePinching = false;
            isOpen = false;
            isFist = false;
            hadPalm = false;
            palmVelocity = Vector3.zero;
            for (int i = 0; i < JointCount; i++)
                jointValid[i] = false;
        }
    }

    /// <summary>
    /// XR Hands에서 손 관절을 읽어 핀치 위치와 인식 여부를 이벤트로 알린다(F-02).
    /// 상태는 바꾸지 않는다. 판단은 SessionController가 한다.
    /// </summary>
    public class HandInput : MonoBehaviour
    {
        /// <summary>한 손 이상이 보이기 시작하거나 모두 사라졌을 때</summary>
        public event Action<bool> TrackingChanged;
        public event Action<HandSide, Vector3> PinchStarted;
        public event Action<HandSide> PinchEnded;
        public event Action<HandSide> MiddlePinchStarted;

        public HandState Left { get { return m_Hands[0]; } }
        public HandState Right { get { return m_Hands[1]; } }
        public bool AnyHandTracked { get; private set; }
        public bool BothHandsTracked { get { return m_Hands[0].isTracked && m_Hands[1].isTracked; } }
        /// <summary>에디터에서 마우스로 손을 흉내 내는 중인지</summary>
        public bool IsSimulated { get; private set; }

        readonly HandState[] m_Hands = { new HandState(), new HandState() };
        static readonly List<XRHandSubsystem> s_Subsystems = new List<XRHandSubsystem>();

        ConstellationConfig m_Config;
        Transform m_Origin;
        Camera m_Camera;
        XRHandSubsystem m_Subsystem;
        float m_NextSubsystemSearch;
        bool m_NullWarned;

        public void Init(ConstellationConfig config, Transform trackingOrigin, Camera headCamera)
        {
            m_Config = config;
            m_Origin = trackingOrigin;
            m_Camera = headCamera;
#if CONSTELLATION_PC_SIM
            // 시뮬레이션 손은 잡는 별이 놓인 거리에서 시작한다.
            m_SimDepth = config.ActiveStarZone.distance;
#endif
        }

        public HandState Get(HandSide side)
        {
            return m_Hands[(int)side];
        }

        void Update()
        {
            if (m_Config == null)
            {
                if (!m_NullWarned)
                {
                    m_NullWarned = true;
                    Debug.LogWarning("[HandInput] Init이 호출되지 않았거나 config가 없음");
                }
                return;
            }

            FindSubsystem();

            bool simulated = false;
#if UNITY_EDITOR
            // 에디터에서는 시뮬레이션 손이 있으면 OpenXR 런타임보다 우선한다.
            simulated = m_Config.editorSimulation && SimulateHands();
#elif CONSTELLATION_PC_SIM
            // PC 빌드에서는 헤드셋 손 추적이 없을 때만 마우스 시뮬레이션을 쓴다(Link로 연결했으면 진짜 손이 우선).
            if (m_Config.editorSimulation && !(m_Subsystem != null && m_Subsystem.running))
                simulated = SimulateHands();
#endif
            bool hasRealHands = !simulated && m_Subsystem != null && m_Subsystem.running;
            if (simulated)
            {
                IsSimulated = true;
            }
            else if (hasRealHands)
            {
                IsSimulated = false;
                ReadHand(m_Subsystem.leftHand, m_Hands[0]);
                ReadHand(m_Subsystem.rightHand, m_Hands[1]);
            }
            else
            {
                IsSimulated = false;
                m_Hands[0].ClearTracking();
                m_Hands[1].ClearTracking();
            }

            UpdateDerived(HandSide.Left);
            UpdateDerived(HandSide.Right);

            bool any = m_Hands[0].isTracked || m_Hands[1].isTracked;
            if (any != AnyHandTracked)
            {
                AnyHandTracked = any;
                if (TrackingChanged != null)
                    TrackingChanged(any);
            }
        }

        void FindSubsystem()
        {
            if (m_Subsystem != null && m_Subsystem.running)
                return;
            if (Time.unscaledTime < m_NextSubsystemSearch)
                return;
            m_NextSubsystemSearch = Time.unscaledTime + 1f;

            SubsystemManager.GetSubsystems(s_Subsystems);
            m_Subsystem = null;
            for (int i = 0; i < s_Subsystems.Count; i++)
            {
                if (s_Subsystems[i] != null && s_Subsystems[i].running)
                {
                    m_Subsystem = s_Subsystems[i];
                    break;
                }
            }
        }

        void ReadHand(XRHand hand, HandState state)
        {
            if (!hand.isTracked)
            {
                state.ClearTracking();
                return;
            }

            int valid = 0;
            for (int i = 0; i < HandState.JointCount; i++)
            {
                // XRHandJointID는 Wrist(=1)부터 LittleTip(=26)까지 이어진다.
                XRHandJointID id = (XRHandJointID)(i + 1);
                Pose pose;
                if (hand.GetJoint(id).TryGetPose(out pose))
                {
                    state.joints[i] = m_Origin != null ? m_Origin.TransformPoint(pose.position) : pose.position;
                    state.jointValid[i] = true;
                    valid++;
                }
                else
                {
                    state.jointValid[i] = false;
                }
            }

            int thumb = XRHandJointID.ThumbTip.ToIndex();
            int index = XRHandJointID.IndexTip.ToIndex();
            int palm = XRHandJointID.Palm.ToIndex();
            int wrist = XRHandJointID.Wrist.ToIndex();
            // 핀치 판정에 필요한 관절이 없으면 인식되지 않은 것으로 본다.
            if (valid == 0 || !state.jointValid[thumb] || !state.jointValid[index] || !state.jointValid[wrist])
            {
                state.ClearTracking();
                return;
            }

            state.isTracked = true;
            state.thumbTip = state.joints[thumb];
            state.indexTip = state.joints[index];
            state.wrist = state.joints[wrist];
            state.palm = state.jointValid[palm] ? state.joints[palm] : state.wrist;
            int middle = XRHandJointID.MiddleTip.ToIndex();
            state.middleTip = state.jointValid[middle] ? state.joints[middle] : state.indexTip;
            state.isOpen = CountExtendedFingers(state) >= 3;
            state.isFist = DetectFist(state, state.isFist);
        }

        // 주먹: 검지·중지·약지 끝이 손목에서 손가락 뿌리(proximal)와 거의 같은 거리까지 들어왔다.
        // 핀치는 검지만 반쯤 굽히므로(끝이 뿌리보다 훨씬 멀다) 주먹과 헷갈리지 않는다.
        // 들어갈 때와 풀릴 때의 기준을 달리 해 경계에서 깜빡이지 않게 한다.
        static bool DetectFist(HandState state, bool wasFist)
        {
            // 꽉 쥔 주먹은 손끝이 뿌리와 거의 같은 거리(약 1.0~1.1배)다. 힘을 빼고 반쯤 쥔 손(약 1.3~1.5배)은 주먹으로 치지 않는다
            // (손을 내리며 쉬는 동안 별이 지워지지 않게).
            float limit = wasFist ? 1.3f : 1.15f;
            return IsCurled(state, XRHandJointID.IndexProximal, XRHandJointID.IndexTip, limit)
                && IsCurled(state, XRHandJointID.MiddleProximal, XRHandJointID.MiddleTip, limit)
                && IsCurled(state, XRHandJointID.RingProximal, XRHandJointID.RingTip, limit);
        }

        static bool IsCurled(HandState state, XRHandJointID proximalId, XRHandJointID tipId, float limit)
        {
            int p = proximalId.ToIndex();
            int t = tipId.ToIndex();
            if (!state.jointValid[p] || !state.jointValid[t])
                return false;
            float toProximal = Vector3.Distance(state.wrist, state.joints[p]);
            float toTip = Vector3.Distance(state.wrist, state.joints[t]);
            return toProximal > 0.001f && toTip < toProximal * limit;
        }

        static int CountExtendedFingers(HandState state)
        {
            int count = 0;
            if (IsExtended(state, XRHandJointID.IndexProximal, XRHandJointID.IndexTip)) count++;
            if (IsExtended(state, XRHandJointID.MiddleProximal, XRHandJointID.MiddleTip)) count++;
            if (IsExtended(state, XRHandJointID.RingProximal, XRHandJointID.RingTip)) count++;
            if (IsExtended(state, XRHandJointID.LittleProximal, XRHandJointID.LittleTip)) count++;
            return count;
        }

        // 손가락을 펴면 손끝이 손목에서 멀어진다. 손 크기와 상관없도록 비율로 본다.
        static bool IsExtended(HandState state, XRHandJointID proximalId, XRHandJointID tipId)
        {
            int p = proximalId.ToIndex();
            int t = tipId.ToIndex();
            if (!state.jointValid[p] || !state.jointValid[t])
                return false;
            float toProximal = Vector3.Distance(state.wrist, state.joints[p]);
            float toTip = Vector3.Distance(state.wrist, state.joints[t]);
            return toProximal > 0.001f && toTip > toProximal * 1.5f;
        }

        void UpdateDerived(HandSide side)
        {
            HandState state = m_Hands[(int)side];
            if (!state.isTracked)
            {
                if (state.isPinching)
                {
                    state.isPinching = false;
                    if (PinchEnded != null)
                        PinchEnded(side);
                }
                state.isMiddlePinching = false;
                state.hadPalm = false;
                return;
            }

            state.pinchPoint = (state.thumbTip + state.indexTip) * 0.5f;

            float dt = Time.unscaledDeltaTime;
            if (state.hadPalm && dt > 0.0001f)
            {
                Vector3 raw = (state.palm - state.lastPalm) / dt;
                state.palmVelocity = Vector3.Lerp(state.palmVelocity, raw, 0.5f);
            }
            else
            {
                state.palmVelocity = Vector3.zero;
            }
            state.lastPalm = state.palm;
            state.hadPalm = true;

            // 시뮬레이션에서는 핀치 여부를 직접 정했으므로 거리로 다시 판정하지 않는다.
            bool pinching = state.isPinching;
            bool middlePinching = state.isMiddlePinching;
            if (!IsSimulated)
            {
                float indexGap = Vector3.Distance(state.thumbTip, state.indexTip);
                float middleGap = Vector3.Distance(state.thumbTip, state.middleTip);
                pinching = Hysteresis(m_PinchLatched[(int)side], indexGap);
                // 엄지가 중지에 더 가까우면 검지 핀치로 치지 않는다.
                middlePinching = Hysteresis(m_MiddleLatched[(int)side], middleGap) && middleGap < indexGap;
                if (middlePinching)
                    pinching = false;
                // 주먹을 쥐는 동안에는 엄지가 검지 옆에 붙어도 별을 잡지 않는다(주먹은 지우기·돌아가기 동작).
                if (state.isFist)
                {
                    pinching = false;
                    middlePinching = false;
                }
            }

            bool wasPinching = m_PinchLatched[(int)side];
            bool wasMiddle = m_MiddleLatched[(int)side];
            m_PinchLatched[(int)side] = pinching;
            m_MiddleLatched[(int)side] = middlePinching;
            state.isPinching = pinching;
            state.isMiddlePinching = middlePinching;

            if (pinching && !wasPinching && PinchStarted != null)
                PinchStarted(side, state.pinchPoint);
            if (!pinching && wasPinching && PinchEnded != null)
                PinchEnded(side);
            if (middlePinching && !wasMiddle && MiddlePinchStarted != null)
                MiddlePinchStarted(side);
        }

        readonly bool[] m_PinchLatched = new bool[2];
        readonly bool[] m_MiddleLatched = new bool[2];

        bool Hysteresis(bool latched, float distance)
        {
            if (latched)
                return distance < m_Config.pinchEndDistance;
            return distance < m_Config.pinchStartDistance;
        }

#if CONSTELLATION_PC_SIM
        // ---------------------------------------------------------------- 시뮬레이션(에디터, PC 빌드)
        // 헤드셋 없이 흐름을 확인하기 위한 것. Quest(안드로이드) 빌드에는 들어가지 않는다.
        //   마우스 이동: 오른손 위치      마우스 왼쪽 버튼: 핀치
        //   휠: 손까지의 거리            H: 손 숨기기/보이기(기본은 보임)
        //   화살표 키 또는 마우스 가운데 버튼 드래그: 둘러보기(헤드셋이 없을 때만)
        //   Space(누르고 있기) 또는 마우스 오른쪽 클릭: 왼손 꺼짐→떨어짐→모음 순환   Z: 되돌리기(GestureDetector가 처리)
        //   F(누르고 있기): 오른손 주먹(지우기)   G(누르고 있기): 왼손 주먹(돌아가기)
        bool m_SimHandVisible = true; // 에디터에서는 기본으로 켜 둔다(H로 끄기)
        bool m_SimWarned;
        int m_SimBothMode;
        float m_SimLogTime;
        float m_SimDepth = 0.5f;
        // 두 손바닥이 약 5cm 떨어지게 왼손을 놓는 위치(손 모양이 좌우 대칭이라 오른손 쪽으로 겹쳐 놓는다).
        const float k_SimTogetherOffset = 0.044f;
        float m_SimYaw;
        float m_SimPitch;

        /// <summary>
        /// 자동 스크린샷용 대본. 켜져 있으면 마우스·키보드 대신 이 값으로 손과 시선을 움직인다(ScreenshotDirector).
        /// </summary>
        public class SimScript
        {
            public bool handVisible;
            public Vector3 point;
            public bool pinch;
            /// <summary>0: 왼손 없음, 1: 두 손 떨어짐, 2: 두 손 모음</summary>
            public int bothMode;
            public float yaw;
            public float pitch;
            /// <summary>오른손 주먹(지우기)</summary>
            public bool rightFist;
            /// <summary>왼손 주먹(돌아가기). 켜면 bothMode가 0이어도 왼손이 보인다.</summary>
            public bool leftFist;
        }

        /// <summary>null이 아니면 대본대로 움직인다.</summary>
        public SimScript Script { get; set; }

        bool SimulateScripted()
        {
            if (m_Origin != null && !UnityEngine.XR.XRSettings.isDeviceActive)
                m_Origin.rotation = Quaternion.Euler(-Script.pitch, Script.yaw, 0f);

            if (!Script.handVisible || m_Camera == null)
            {
                m_Hands[0].ClearTracking();
                m_Hands[1].ClearTracking();
                return true;
            }

            FillSimulatedHand(m_Hands[1], Script.point, Script.pinch, false, Script.rightFist);
            if (Script.leftFist)
                FillSimulatedHand(m_Hands[0], Script.point - m_Camera.transform.right * 0.3f, false, true, true);
            else if (Script.bothMode == 1)
                FillSimulatedHand(m_Hands[0], Script.point - m_Camera.transform.right * 0.3f, false, true);
            else if (Script.bothMode == 2)
                FillSimulatedHand(m_Hands[0], Script.point + m_Camera.transform.right * k_SimTogetherOffset, false, true);
            else
                m_Hands[0].ClearTracking();
            return true;
        }

        bool SimulateHands()
        {
            if (Script != null)
                return SimulateScripted();

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null || m_Camera == null)
            {
                if (!m_SimWarned)
                {
                    m_SimWarned = true;
                    Debug.LogWarning("[HandInput] 시뮬레이션 불가: keyboard=" + (keyboard != null) + " mouse=" + (mouse != null) + " camera=" + (m_Camera != null));
                }
                return false;
            }

            if (keyboard.hKey.wasPressedThisFrame)
            {
                m_SimHandVisible = !m_SimHandVisible;
                Debug.Log("[HandInput] 시뮬레이션 손 " + (m_SimHandVisible ? "켜짐" : "꺼짐"));
            }
            if (!m_SimHandVisible)
                return false;

            SimulateLook(keyboard, mouse);

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                m_SimDepth = Mathf.Clamp(m_SimDepth + Mathf.Sign(scroll) * 0.03f, 0.2f, 1.2f);

            Vector2 pointer = mouse.position.ReadValue();
            Ray ray = m_Camera.ScreenPointToRay(new Vector3(pointer.x, pointer.y, 0f));
            Vector3 point = ray.origin + ray.direction * m_SimDepth;

            HandState right = m_Hands[1];
            // F: 오른손 주먹(짧게 쥐면 마지막 별 지우기, 길게 쥐면 전부 지우기)
            FillSimulatedHand(right, point, mouse.leftButton.isPressed, false, keyboard.fKey.isPressed);

            HandState left = m_Hands[0];
            // G: 왼손 주먹(쥐고 있으면 돌아가기)
            if (keyboard.gKey.isPressed)
            {
                FillSimulatedHand(left, point - m_Camera.transform.right * 0.3f, false, true, true);
                return true;
            }
            // 마우스 오른쪽 클릭(키 입력이 안 먹는 환경용): 끔 → 두 손 떨어뜨림 → 두 손 모음 → 끔 순으로 돈다.
            // 완성 제스처는 한 번 떼었다가 모아야 인식하므로 '떨어뜨림' 단계가 필요하다.
            if (mouse.rightButton.wasPressedThisFrame)
                m_SimBothMode = (m_SimBothMode + 1) % 3;
            if (keyboard.spaceKey.isPressed)
                FillSimulatedHand(left, point + m_Camera.transform.right * k_SimTogetherOffset, false, true);
            else if (m_SimBothMode == 1)
                FillSimulatedHand(left, point - m_Camera.transform.right * 0.3f, false, true);
            else if (m_SimBothMode == 2)
                FillSimulatedHand(left, point + m_Camera.transform.right * k_SimTogetherOffset, false, true);
            else
                left.ClearTracking();
            return true;
        }

        // 헤드셋 없이도 위쪽 별을 볼 수 있게 리그를 돌린다. 헤드셋이 연결되어 있으면 건드리지 않는다.
        void SimulateLook(Keyboard keyboard, Mouse mouse)
        {
            if (m_Origin == null || UnityEngine.XR.XRSettings.isDeviceActive)
                return;

            float yaw = 0f;
            float pitch = 0f;
            float keyStep = 60f * Time.unscaledDeltaTime;
            if (keyboard.leftArrowKey.isPressed) yaw -= keyStep;
            if (keyboard.rightArrowKey.isPressed) yaw += keyStep;
            if (keyboard.upArrowKey.isPressed) pitch += keyStep;
            if (keyboard.downArrowKey.isPressed) pitch -= keyStep;
            if (mouse.middleButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * 0.15f;
                pitch += delta.y * 0.15f;
            }
            if (yaw == 0f && pitch == 0f)
                return;

            m_SimYaw += yaw;
            m_SimPitch = Mathf.Clamp(m_SimPitch + pitch, -60f, 80f);
            m_Origin.rotation = Quaternion.Euler(-m_SimPitch, m_SimYaw, 0f);
        }

        // 마우스 위치에 엄지·검지 끝이 오도록 가짜 손을 만든다. 손 표시를 에디터에서 볼 수 있게 관절을 모두 채운다.
        void FillSimulatedHand(HandState state, Vector3 point, bool pinching, bool leftHand, bool fist = false)
        {
            Transform cam = m_Camera.transform;
            if (fist)
                HandPose.FillFist(state, point, cam.right, cam.up, cam.forward, 1f, leftHand);
            else
                HandPose.Fill(state, point, cam.right, cam.up, cam.forward, pinching ? 1f : 0f, leftHand);
            // 시뮬레이션에서는 핀치·주먹 여부를 직접 정한다.
            state.isPinching = pinching && !fist;
            state.isOpen = !pinching && !fist;
            state.isFist = fist;
        }
#endif
    }
}
