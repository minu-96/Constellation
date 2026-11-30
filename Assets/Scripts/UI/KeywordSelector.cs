using System;
using TMPro;
using UnityEngine;

namespace Constellation
{
    /// <summary>
    /// 키워드 아이콘 3개를 보여 주고 핀치로 하나를 고르게 한다(F-03).
    /// 고른 키워드는 Selected 이벤트로 알린다. 저장과 상태 전환은 SessionController가 한다.
    /// </summary>
    public class KeywordSelector : MonoBehaviour
    {
        public event Action<KeywordDefinition> Selected;

        class Orb
        {
            public KeywordDefinition keyword;
            public Transform transform;
            public GlowSprite halo;
            public GlowSprite icon;
            public TextMeshPro label;
            public float scale = 1f;
            public float brightness;
        }

        ConstellationConfig m_Config;
        HandInput m_Hands;
        Transform m_Root;
        Orb[] m_Orbs;
        float m_Spacing;
        bool m_Visible;
        int m_Chosen = -1;
        float m_ChosenTime;

        public void Init(ConstellationConfig config, HandInput hands)
        {
            m_Config = config;
            m_Hands = hands;
            m_Hands.PinchStarted += OnPinchStarted;
            m_Root = new GameObject("Keyword Orbs").transform;
            m_Root.SetParent(transform, false);
            Build(m_Config.keywords ?? new KeywordDefinition[0], null, m_Config.keywordSpacing);
            m_Root.gameObject.SetActive(false);
        }

        /// <summary>
        /// 고를 거리를 바꾼다(모드 고르기, 진짜 별자리 고르기에 같은 화면을 쓴다).
        /// icons가 null이거나 칸이 비어 있으면 id로 그린 아이콘을 쓴다.
        /// </summary>
        public void SetItems(KeywordDefinition[] items, Texture2D[] icons, float spacing)
        {
            for (int i = m_Root.childCount - 1; i >= 0; i--)
                Destroy(m_Root.GetChild(i).gameObject);
            Build(items ?? new KeywordDefinition[0], icons, spacing);
        }

        void OnDestroy()
        {
            if (m_Hands != null)
                m_Hands.PinchStarted -= OnPinchStarted;
        }

        void Build(KeywordDefinition[] keywords, Texture2D[] icons, float spacing)
        {
            m_Spacing = spacing;
            m_Orbs = new Orb[keywords.Length];
            float iconSize = m_Config.keywordIconSize;
            for (int i = 0; i < keywords.Length; i++)
            {
                Orb orb = new Orb();
                orb.keyword = keywords[i];
                orb.transform = new GameObject("Orb " + keywords[i].id).transform;
                orb.transform.SetParent(m_Root, false);

                // 체험자를 둥글게 감싸도록 호 위에 놓는다.
                float offset = (i - (keywords.Length - 1) * 0.5f) * spacing;
                float angle = offset / Mathf.Max(0.1f, m_Config.keywordDistance);
                Vector3 local = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * m_Config.keywordDistance;
                orb.transform.localPosition = local;
                orb.transform.localRotation = Quaternion.LookRotation(local.normalized, Vector3.up);

                orb.halo = GlowSprite.Create("Halo", orb.transform, iconSize * 2.1f, keywords[i].color, 0f);
                orb.halo.SetCore(0.12f);
                orb.icon = GlowSprite.Create("Icon", orb.transform, iconSize, keywords[i].color, 0f);
                Texture2D icon = icons != null && i < icons.Length && icons[i] != null ? icons[i] : IconPainter.Get(keywords[i].id);
                orb.icon.SetShapeTexture(icon);

                float labelSize = iconSize * 0.3f;
                orb.label = TextFactory.Create("Label", orb.transform, labelSize, new Vector2(spacing * 0.95f, labelSize * 5f),
                    TextAlignmentOptions.Top, m_Config.textColor);
                orb.label.richText = true; // 두 번째 줄(설명)을 작게 쓴다
                // 긴 이름('페르세우스자리')이 마지막 한 글자만 다음 줄로 넘어가지 않게, 줄은 \n에서만 바꾸고 넘치면 글자를 줄인다.
                orb.label.textWrappingMode = TextWrappingModes.NoWrap;
                TextFactory.EnableAutoSize(orb.label, labelSize * 0.55f, labelSize);
                orb.label.transform.localPosition = new Vector3(0f, -iconSize * 0.75f - labelSize * 2.5f, 0f);
                orb.label.text = keywords[i].label;
                orb.label.alpha = 0f;

                m_Orbs[i] = orb;
            }
        }

        /// <summary>아이콘을 체험자 앞에 띄운다.</summary>
        public void Show(Vector3 anchorPosition, Quaternion anchorRotation)
        {
            m_Root.position = anchorPosition + Vector3.down * m_Config.keywordDrop;
            m_Root.rotation = anchorRotation;
            m_Chosen = -1;
            m_Visible = true;
            for (int i = 0; i < m_Orbs.Length; i++)
            {
                m_Orbs[i].scale = 1f;
                m_Orbs[i].brightness = 0f;
            }
            m_Root.gameObject.SetActive(true);
        }

        /// <summary>아이콘을 서서히 지운다.</summary>
        public void Hide()
        {
            m_Visible = false;
        }

        void OnPinchStarted(HandSide side, Vector3 position)
        {
            if (!m_Visible || m_Chosen >= 0)
                return;

            int best = FindNearest(position, m_Config.keywordGrabRadius);
            if (best < 0)
                return;

            m_Chosen = best;
            m_ChosenTime = Time.time;
            if (Selected != null)
                Selected(m_Orbs[best].keyword);
        }

        public int OrbCount { get { return m_Orbs != null ? m_Orbs.Length : 0; } }

        /// <summary>n번째 아이콘의 위치(월드).</summary>
        public Vector3 GetOrbPosition(int index)
        {
            return m_Orbs[Mathf.Clamp(index, 0, m_Orbs.Length - 1)].transform.position;
        }

        int FindNearest(Vector3 position, float radius)
        {
            int best = -1;
            float bestDistance = radius;
            for (int i = 0; i < m_Orbs.Length; i++)
            {
                float distance = Vector3.Distance(position, m_Orbs[i].transform.position);
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }

        void Update()
        {
            if (m_Config == null || !m_Root.gameObject.activeSelf)
                return;

            int hoverLeft = -1;
            int hoverRight = -1;
            if (m_Visible && m_Chosen < 0)
            {
                float hoverRadius = m_Config.keywordGrabRadius * 1.3f;
                if (m_Hands.Left.isTracked)
                    hoverLeft = FindNearest(m_Hands.Left.pinchPoint, hoverRadius);
                if (m_Hands.Right.isTracked)
                    hoverRight = FindNearest(m_Hands.Right.pinchPoint, hoverRadius);
            }

            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            float maxBrightness = 0f;
            for (int i = 0; i < m_Orbs.Length; i++)
            {
                Orb orb = m_Orbs[i];
                bool hovered = i == hoverLeft || i == hoverRight;
                bool chosen = i == m_Chosen;

                float targetBrightness = m_Visible ? 1f : 0f;
                float targetScale = 1f;
                if (hovered)
                {
                    targetBrightness = 1.6f;
                    targetScale = 1.25f;
                }
                if (m_Chosen >= 0)
                {
                    // 선택 효과: 고른 아이콘은 커지며 번쩍이고, 나머지는 사라진다.
                    if (chosen)
                    {
                        float pulse = Mathf.Clamp01((Time.time - m_ChosenTime) / 0.35f);
                        targetBrightness = m_Visible ? Mathf.Lerp(3.2f, 1.8f, pulse) : 0f;
                        targetScale = 1.5f;
                    }
                    else
                    {
                        targetBrightness = 0f;
                        targetScale = 0.8f;
                    }
                }

                orb.brightness = Mathf.Lerp(orb.brightness, targetBrightness, k);
                orb.scale = Mathf.Lerp(orb.scale, targetScale, k);
                orb.transform.localScale = Vector3.one * orb.scale;
                orb.icon.SetIntensity(orb.brightness * 1.4f);
                orb.halo.SetIntensity(orb.brightness * 0.5f);
                orb.label.alpha = Mathf.Clamp01(orb.brightness);
                maxBrightness = Mathf.Max(maxBrightness, orb.brightness);
            }

            // 다 사라지면 오브젝트를 꺼 둔다.
            if (!m_Visible && maxBrightness < 0.02f)
                m_Root.gameObject.SetActive(false);
        }
    }
}
