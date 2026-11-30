using TMPro;
using UnityEngine;

namespace Constellation
{
    /// <summary>
    /// 처음 쓰는 사람에게 손 모양을 시범으로 보여 준다. 반투명한 시범 손이 동작을 되풀이한다.
    ///  - 핀치: 목표(키워드 아이콘이나 별) 앞에서 엄지와 검지를 맞댔다 뗀다.
    ///  - 끌어서 잇기: 별을 집은 채 다음 별까지 옮겨 가서 놓는다.
    ///  - 왼손 취소: 왼손으로 살짝 집었다 놓는다.
    ///  - 주먹: 오른손 주먹을 쥐었다 편다(지우기), 왼손 주먹을 쥐고 있다(돌아가기).
    ///  - 양손 모으기: 소원을 빌듯이 손바닥을 마주 보게 세운 두 손이 가운데로 모인다.
    /// 언제 보여 줄지는 SessionController가 정한다(한동안 입력이 없을 때).
    /// </summary>
    public class GestureGuide : MonoBehaviour
    {
        enum Demo
        {
            None,
            Pinch,
            Drag,
            LeftTap,
            HandsTogether,
            FistUndo,
            FistBack
        }

        Transform m_Head;
        ConstellationConfig m_Config;
        TextMeshPro m_Label;
        HandState m_Right;
        HandState m_Left;
        Demo m_Demo = Demo.None;
        Vector3 m_Target;
        Vector3 m_DragTo;
        float m_Time;

        const float k_PinchCycle = 2.0f;
        const float k_TogetherCycle = 2.4f;
        const float k_DragCycle = 2.8f;
        const float k_TapCycle = 1.4f;
        const float k_FistCycle = 2.2f;

        public bool IsShowing { get { return m_Demo != Demo.None; } }

        public void Init(HandVisual handVisual, Transform head, ConstellationConfig config = null)
        {
            m_Head = head;
            m_Config = config;
            m_Right = handVisual.CreateGhost("Guide Hand Right");
            m_Left = handVisual.CreateGhost("Guide Hand Left");
            if (config != null)
            {
                // 시범 손 옆의 짧은 이름표("집기" 등). 할 일을 그 자리에서 알려 준다.
                m_Label = TextFactory.Create("Guide Label", transform, 0.022f, new Vector2(0.3f, 0.05f), TextAlignmentOptions.Center, config.textAccentColor);
                m_Label.gameObject.SetActive(false);
            }
        }

        string LabelFor(Demo demo)
        {
            if (m_Config == null || !m_Config.showGestureLabels)
                return string.Empty;
            switch (demo)
            {
                case Demo.Pinch: return m_Config.msgLabelPinch;
                case Demo.Drag: return m_Config.msgLabelDrag;
                case Demo.LeftTap: return m_Config.msgLabelLeftTap;
                case Demo.HandsTogether: return m_Config.msgLabelHandsTogether;
                case Demo.FistUndo: return m_Config.msgLabelFistUndo;
                case Demo.FistBack: return m_Config.msgLabelFistBack;
                default: return string.Empty;
            }
        }

        /// <summary>목표 위치에서 핀치하는 시범을 되풀이한다.</summary>
        public void ShowPinch(Vector3 target)
        {
            if (m_Demo != Demo.Pinch)
                m_Time = 0f;
            m_Demo = Demo.Pinch;
            m_Target = target;
        }

        /// <summary>from의 별을 집어 to의 별까지 끌고 가서 놓는 시범을 되풀이한다.</summary>
        public void ShowDrag(Vector3 from, Vector3 to)
        {
            if (m_Demo != Demo.Drag)
                m_Time = 0f;
            m_Demo = Demo.Drag;
            m_Target = from;
            m_DragTo = to;
        }

        /// <summary>왼손으로 살짝 집었다 놓는 시범(마지막 선 취소)을 되풀이한다.</summary>
        public void ShowLeftTap(Vector3 point)
        {
            if (m_Demo != Demo.LeftTap)
                m_Time = 0f;
            m_Demo = Demo.LeftTap;
            m_Target = point;
        }

        /// <summary>오른손 주먹을 쥐었다 펴는 시범(마지막 별 지우기)을 되풀이한다.</summary>
        public void ShowFistUndo(Vector3 point)
        {
            if (m_Demo != Demo.FistUndo)
                m_Time = 0f;
            m_Demo = Demo.FistUndo;
            m_Target = point;
        }

        /// <summary>왼손 주먹을 쥐고 잠시 있는 시범(이전 단계로 돌아가기)을 되풀이한다.</summary>
        public void ShowFistBack(Vector3 point)
        {
            if (m_Demo != Demo.FistBack)
                m_Time = 0f;
            m_Demo = Demo.FistBack;
            m_Target = point;
        }

        /// <summary>주어진 위치를 가운데로 두 손을 모으는 시범을 되풀이한다.</summary>
        public void ShowHandsTogether(Vector3 center)
        {
            if (m_Demo != Demo.HandsTogether)
                m_Time = 0f;
            m_Demo = Demo.HandsTogether;
            m_Target = center;
        }

        public void Hide()
        {
            m_Demo = Demo.None;
            if (m_Label != null)
                m_Label.gameObject.SetActive(false);
            if (m_Right != null)
                m_Right.ClearTracking();
            if (m_Left != null)
                m_Left.ClearTracking();
        }

        void Update()
        {
            if (m_Demo == Demo.None || m_Head == null)
                return;

            m_Time += Time.deltaTime;

            // 시범 손은 체험자와 같은 방향을 보고 선다(손등이 보인다).
            Vector3 forward = m_Target - m_Head.position;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = m_Head.forward;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            UpdateLabel();

            if (m_Demo == Demo.Pinch)
            {
                float t = (m_Time % k_PinchCycle) / k_PinchCycle;
                // 다가온다 → 맞댄다 → 잠깐 유지 → 뗀다
                float approach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.3f));
                float pinch = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.15f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.75f) / 0.15f)));
                // 목표보다 조금 앞(체험자 쪽)에서 시작해 목표에 닿는다.
                Vector3 point = m_Target - forward * (0.05f * (1f - approach));
                HandPose.Fill(m_Right, point, right, Vector3.up, forward, pinch, false);
                m_Left.ClearTracking();
            }
            else if (m_Demo == Demo.Drag)
            {
                float t = (m_Time % k_DragCycle) / k_DragCycle;
                // 첫 별에 다가가 집고 → 집은 채 다음 별로 옮겨 가고 → 놓고 → 잠깐 쉰다.
                float approach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.15f));
                float pinch = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 0.08f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.72f) / 0.08f)));
                float move = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.25f) / 0.42f));
                Vector3 point = Vector3.Lerp(m_Target, m_DragTo, move) - forward * (0.05f * (1f - approach));
                HandPose.Fill(m_Right, point, right, Vector3.up, forward, pinch, false);
                m_Left.ClearTracking();
            }
            else if (m_Demo == Demo.FistUndo || m_Demo == Demo.FistBack)
            {
                float t = (m_Time % k_FistCycle) / k_FistCycle;
                // 편 손 → 쥔다 → 쥔 채로 머문다(돌아가기는 더 오래) → 편다
                float holdEnd = m_Demo == Demo.FistBack ? 0.8f : 0.55f;
                float curl = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 0.12f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - holdEnd) / 0.12f)));
                bool leftHand = m_Demo == Demo.FistBack;
                HandPose.FillFist(leftHand ? m_Left : m_Right, m_Target, right, Vector3.up, forward, curl, leftHand);
                (leftHand ? m_Right : m_Left).ClearTracking();
            }
            else if (m_Demo == Demo.LeftTap)
            {
                float t = (m_Time % k_TapCycle) / k_TapCycle;
                // 짧게 집었다 바로 놓는다.
                float pinch = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 0.1f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.5f) / 0.1f)));
                HandPose.Fill(m_Left, m_Target, right, Vector3.up, forward, pinch, true);
                m_Right.ClearTracking();
            }
            else
            {
                float t = (m_Time % k_TogetherCycle) / k_TogetherCycle;
                // 소원을 빌듯이: 손바닥이 서로 마주 보게 세운 두 손이 가운데로 모여 잠깐 머문다.
                float together = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 0.35f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.85f) / 0.15f)));
                float spread = Mathf.Lerp(0.16f, 0.012f, together);
                // HandPose의 기준점(엄지·검지 끝 가운데)은 손바닥보다 손끝 쪽에 있으므로, 손바닥이 가운데 오도록 살짝 올린다.
                Vector3 center = m_Target + Vector3.up * 0.08f;
                // 오른손: 손등이 오른쪽, 엄지가 체험자 쪽. 왼손은 그 거울.
                HandPose.Fill(m_Right, center + right * spread, forward, Vector3.up, right, 0f, false);
                HandPose.Fill(m_Left, center - right * spread, -forward, Vector3.up, -right, 0f, true);
            }
        }
        void UpdateLabel()
        {
            if (m_Label == null)
                return;
            string text = LabelFor(m_Demo);
            m_Label.gameObject.SetActive(text.Length > 0);
            if (text.Length == 0)
                return;
            m_Label.text = text;
            // 목표 바로 아래, 체험자를 보게
            Vector3 position = m_Target - Vector3.up * (m_Demo == Demo.HandsTogether ? 0.05f : 0.075f);
            m_Label.transform.position = position;
            Vector3 away = position - m_Head.position;
            if (away.sqrMagnitude > 0.0001f)
                m_Label.transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
            m_Label.alpha = 0.75f + 0.25f * Mathf.Sin(m_Time * 3f);
        }
    }
}
