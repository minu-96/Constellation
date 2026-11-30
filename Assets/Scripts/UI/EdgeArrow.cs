using UnityEngine;

namespace Constellation
{
    /// <summary>
    /// 봐야 할 것이 시야 밖에 있을 때 시야 가장자리에 작은 빛 화살표를 띄운다.
    /// 그쪽을 보면 사라진다. 무엇을 가리킬지는 SessionController가 SetTarget으로 정한다.
    /// </summary>
    public class EdgeArrow : MonoBehaviour
    {
        ConstellationConfig m_Config;
        Transform m_Head;
        LineRenderer m_Chevron;
        GlowSprite m_Tip;
        bool m_HasTarget;
        Vector3 m_Target;
        float m_Alpha;

        // 시선에서 이 각도(도) 안에 들어오면 보이는 것으로 본다.
        const float k_VisibleAngle = 28f;
        // 화살표를 띄우는 위치: 시선에서 대상 쪽으로 이만큼(도) 기울인 곳
        const float k_EdgeAngle = 20f;
        const float k_Distance = 1.2f;

        public void Init(ConstellationConfig config, Transform head)
        {
            m_Config = config;
            m_Head = head;
            m_Chevron = VisualFactory.CreateLine("Edge Arrow", transform, 0.012f, config.textAccentColor, false);
            m_Chevron.positionCount = 3;
            m_Chevron.alignment = LineAlignment.TransformZ;
            m_Chevron.SetPositions(new[] { new Vector3(-0.03f, 0.035f, 0f), new Vector3(0.025f, 0f, 0f), new Vector3(-0.03f, -0.035f, 0f) });
            m_Tip = GlowSprite.Create("Edge Arrow Glow", transform, 0.09f, config.textAccentColor, 0.6f);
            SetVisible(false);
        }

        /// <summary>가리킬 곳(월드). null이면 화살표를 끈다.</summary>
        public void SetTarget(Vector3? target)
        {
            m_HasTarget = target.HasValue;
            if (target.HasValue)
                m_Target = target.Value;
        }

        public void Clear()
        {
            m_HasTarget = false;
        }

        void SetVisible(bool visible)
        {
            m_Chevron.enabled = visible;
            m_Tip.SetVisible(visible);
        }

        void LateUpdate()
        {
            if (m_Config == null || m_Head == null)
                return;

            bool show = false;
            Vector3 toTarget = Vector3.forward;
            if (m_Config.enableEdgeArrows && m_HasTarget)
            {
                toTarget = m_Target - m_Head.position;
                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    toTarget.Normalize();
                    show = Vector3.Angle(m_Head.forward, toTarget) > k_VisibleAngle;
                }
            }

            m_Alpha = Mathf.MoveTowards(m_Alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            SetVisible(m_Alpha > 0.01f);
            if (m_Alpha <= 0.01f)
                return;

            // 시선에서 대상 쪽으로 기울인 방향에 화살표를 두고, 화살표 끝이 대상 쪽을 향하게 돌린다.
            Vector3 forward = m_Head.forward;
            Vector3 axis = Vector3.Cross(forward, toTarget);
            if (axis.sqrMagnitude < 0.000001f)
                axis = m_Head.up;
            Vector3 direction = Quaternion.AngleAxis(k_EdgeAngle, axis.normalized) * forward;
            transform.position = m_Head.position + direction * k_Distance;

            // 화면 위에서 대상이 있는 쪽(머리 기준 오른쪽·위쪽 성분)으로 화살표를 돌린다.
            Vector3 local = m_Head.InverseTransformDirection(toTarget);
            float roll = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.LookRotation(direction, m_Head.up) * Quaternion.Euler(0f, 0f, roll);

            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            Color color = m_Config.textAccentColor;
            color.a = m_Alpha * pulse;
            m_Chevron.startColor = color;
            m_Chevron.endColor = color;
            m_Tip.SetIntensity(0.5f * m_Alpha * pulse);
        }
    }
}
