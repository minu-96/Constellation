using System;
using System.Collections.Generic;
using UnityEngine;

namespace Constellation
{
    /// <summary>
    /// 하늘에 올리기. '남기기'를 고르면 체험자가 이은 별자리가 금빛 그대로 작아지며 모두의 하늘 속 제자리로 날아간다.
    /// 무인 장기 전시에서 체험자가 가져가는 마지막 장면이고, 다음 체험자는 대기 화면에서 그 별자리를 보게 된다.
    ///  1) Begin: 이은 별 자리에서 같은 모양을 띄우고 살짝 숨 쉬듯 반짝인다(서버 번호를 기다리는 동안).
    ///  2) FlyTo: 번호로 정해진 하늘 자리까지 날아간다. 방향은 구면으로, 거리는 지수로 보간해 자연스럽게 작아진다.
    ///  3) 도착하면 Arrived를 알리고 한 번 반짝인 뒤 사라진다(그 자리에는 SharedSky가 같은 별자리를 그린다).
    /// 보여 주기만 한다. 상태 전환은 SessionController가 한다.
    /// </summary>
    public class SkyAscend : MonoBehaviour
    {
        enum Phase
        {
            None,
            Waiting,
            Flying,
            Arrived
        }

        /// <summary>하늘 자리에 닿은 순간.</summary>
        public event Action Arrived;

        ConstellationConfig m_Config;
        LineRenderer m_Line;
        readonly List<GlowSprite> m_Stars = new List<GlowSprite>();
        readonly List<Vector3> m_StartDirections = new List<Vector3>();
        readonly List<float> m_StartDistances = new List<float>();
        readonly List<Vector3> m_EndDirections = new List<Vector3>();
        readonly List<float> m_EndDistances = new List<float>();
        Vector3[] m_Positions = new Vector3[0];
        Vector3 m_Origin;
        Phase m_Phase;
        float m_Time;
        float m_StartLineAngle;
        float m_StartStarAngle;
        float m_EndLineAngle;
        float m_EndStarAngle;

        public bool IsActive { get { return m_Phase != Phase.None; } }
        public bool IsFlying { get { return m_Phase == Phase.Flying; } }
        public bool HasArrived { get { return m_Phase == Phase.Arrived; } }

        public void Init(ConstellationConfig config)
        {
            m_Config = config;
            m_Line = VisualFactory.CreateLine("Ascend Line", transform, 0.01f, config.lineColor, true);
            m_Line.enabled = false;
        }

        /// <summary>
        /// 이은 별들의 월드 위치(이은 순서)에서 시작한다.
        /// </summary>
        /// <param name="origin">체험자의 머리 위치. 이 점을 중심으로 날아간다</param>
        /// <param name="color">선 색(키워드 색)</param>
        public void Begin(IList<Vector3> worldPoints, Vector3 origin, Color color)
        {
            Stop();
            if (worldPoints == null || worldPoints.Count < 2)
                return;

            m_Origin = origin;
            for (int i = 0; i < worldPoints.Count; i++)
            {
                Vector3 offset = worldPoints[i] - origin;
                float distance = Mathf.Max(0.05f, offset.magnitude);
                m_StartDirections.Add(offset / distance);
                m_StartDistances.Add(distance);
            }

            // 시작할 때의 굵기와 크기는 별 잇기 때와 같은 각도로 맞춘다. 날아가는 동안 그 각도를 모두의 하늘 쪽으로 옮긴다.
            float startDistance = Average(m_StartDistances);
            m_StartLineAngle = m_Config.lineWidth / startDistance;
            m_StartStarAngle = m_Config.starSizeRange.y * 0.8f / startDistance;

            m_Line.sharedMaterial.SetColor(VisualFactory.ColorId, color);
            m_Line.positionCount = worldPoints.Count;
            m_Positions = new Vector3[worldPoints.Count];
            m_Line.enabled = true;
            while (m_Stars.Count < worldPoints.Count)
                m_Stars.Add(GlowSprite.Create("Ascend Star", transform, 0.03f, m_Config.starSelectedColor, 1.6f));
            for (int i = 0; i < m_Stars.Count; i++)
                m_Stars[i].gameObject.SetActive(i < worldPoints.Count);

            m_Phase = Phase.Waiting;
            m_Time = 0f;
            Apply(0f, 0f);
        }

        /// <summary>
        /// 하늘 자리(월드 위치, 시작과 같은 순서)로 날아가기 시작한다.
        /// </summary>
        /// <param name="lineAngle">도착했을 때 선 굵기(라디안). 모두의 하늘과 맞춘다</param>
        /// <param name="starAngle">도착했을 때 별 크기(라디안)</param>
        public void FlyTo(IList<Vector3> targets, float lineAngle, float starAngle)
        {
            if (m_Phase != Phase.Waiting || targets == null || targets.Count != m_StartDirections.Count)
            {
                // 자리를 모르면 날아가지 않고 그 자리에서 사라진다.
                if (m_Phase == Phase.Waiting)
                    Finish();
                return;
            }
            m_EndDirections.Clear();
            m_EndDistances.Clear();
            for (int i = 0; i < targets.Count; i++)
            {
                Vector3 offset = targets[i] - m_Origin;
                float distance = Mathf.Max(0.05f, offset.magnitude);
                m_EndDirections.Add(offset / distance);
                m_EndDistances.Add(distance);
            }
            m_EndLineAngle = lineAngle;
            m_EndStarAngle = starAngle;
            m_Phase = Phase.Flying;
            m_Time = 0f;
        }

        public void Stop()
        {
            m_Phase = Phase.None;
            m_StartDirections.Clear();
            m_StartDistances.Clear();
            m_EndDirections.Clear();
            m_EndDistances.Clear();
            if (m_Line != null)
            {
                m_Line.enabled = false;
                m_Line.positionCount = 0;
            }
            for (int i = 0; i < m_Stars.Count; i++)
                m_Stars[i].gameObject.SetActive(false);
        }

        void Update()
        {
            if (m_Phase == Phase.None)
                return;
            m_Time += Time.deltaTime;

            switch (m_Phase)
            {
                case Phase.Waiting:
                    // 번호를 기다리는 동안 숨 쉬듯 반짝인다.
                    Apply(0f, 0.25f + 0.25f * Mathf.Sin(m_Time * 5f));
                    break;

                case Phase.Flying:
                    float duration = Mathf.Max(0.5f, m_Config.ascendSeconds);
                    float t = Mathf.Clamp01(m_Time / duration);
                    // 천천히 떠올라 속도를 냈다가 자리 가까이에서 부드럽게 멈춘다.
                    float eased = t * t * (3f - 2f * t);
                    Apply(eased, 0.3f * Mathf.Sin(t * Mathf.PI));
                    if (t >= 1f)
                    {
                        m_Phase = Phase.Arrived;
                        m_Time = 0f;
                        if (Arrived != null)
                            Arrived();
                    }
                    break;

                case Phase.Arrived:
                    // 도착: 한 번 반짝이고 사라진다(그 자리에는 모두의 하늘이 같은 모양을 그린다).
                    float fade = 1f - Mathf.Clamp01(m_Time / 0.8f);
                    Apply(1f, 1.2f * fade, fade);
                    if (m_Time >= 0.8f)
                        Finish();
                    break;
            }
        }

        void Finish()
        {
            Stop();
        }

        void Apply(float progress, float glow, float alpha = 1f)
        {
            bool flying = m_EndDirections.Count == m_StartDirections.Count && progress > 0f;
            float average = 0f;
            for (int i = 0; i < m_StartDirections.Count; i++)
            {
                Vector3 direction = m_StartDirections[i];
                float distance = m_StartDistances[i];
                if (flying)
                {
                    direction = Vector3.Slerp(m_StartDirections[i], m_EndDirections[i], progress);
                    distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(m_StartDistances[i]), Mathf.Log(m_EndDistances[i]), progress));
                }
                m_Positions[i] = m_Origin + direction * distance;
                average += distance;
            }
            average /= Mathf.Max(1, m_StartDirections.Count);

            float lineAngle = flying ? Mathf.Lerp(m_StartLineAngle, m_EndLineAngle, progress) : m_StartLineAngle;
            float starAngle = flying ? Mathf.Lerp(m_StartStarAngle, m_EndStarAngle, progress) : m_StartStarAngle;
            m_Line.SetPositions(m_Positions);
            m_Line.widthMultiplier = lineAngle * average;
            Color tint = new Color(1f, 1f, 1f, alpha);
            m_Line.startColor = tint;
            m_Line.endColor = tint;

            for (int i = 0; i < m_StartDirections.Count && i < m_Stars.Count; i++)
            {
                GlowSprite star = m_Stars[i];
                star.transform.position = m_Positions[i];
                float distance = (m_Positions[i] - m_Origin).magnitude;
                star.SetSize(starAngle * distance * (1f + glow));
                star.SetIntensity((1.4f + glow) * alpha);
            }
        }

        static float Average(List<float> values)
        {
            float sum = 0f;
            for (int i = 0; i < values.Count; i++)
                sum += values[i];
            return values.Count > 0 ? sum / values.Count : 1f;
        }
    }
}
