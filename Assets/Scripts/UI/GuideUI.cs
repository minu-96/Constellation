using TMPro;
using UnityEngine;

namespace Constellation
{
    /// <summary>
    /// 상황별 안내 문구를 하늘에 띄운다(F-15).
    /// 문구는 세 가지다. 큰 제목(대기 화면), 지금 할 일(hint), 경고나 알림(alert).
    ///
    /// 따라오는 방식(config.guideFollowMode)
    ///  - LazyGaze(기본): 보고 있는 곳에서 조금 아래(guideGazeOffset)에 둔다. 위를 보면 같이 올라간다.
    ///    시선이 guideDeadzone보다 많이 벗어날 때만 부드럽게 따라오므로, 조금씩 둘러볼 때는 흔들리지 않는다.
    ///    시선 한가운데는 비워 두고, 별을 잇는 동안에는 흐리게, 오래 떠 있으면 작은 별 아이콘으로 접는다.
    ///  - Horizon(예전 방식): 고개 방향(좌우)만 따라오고 높이는 SetElevation으로 고정한다.
    /// </summary>
    public class GuideUI : MonoBehaviour
    {
        ConstellationConfig m_Config;
        Transform m_Head;
        Transform m_Panel;
        TextMeshPro m_Title;
        TextMeshPro m_Hint;
        TextMeshPro m_Alert;
        MeshRenderer m_Backdrop;
        Material m_BackdropMaterial;
        GlowSprite m_CollapsedIcon;

        string m_HintText = string.Empty;
        string m_TitleText = string.Empty;
        string m_StickyAlert = string.Empty;
        string m_FlashAlert = string.Empty;
        float m_FlashUntil;
        float m_Elevation;
        bool m_Placed;

        float m_HintAlpha;
        float m_AlertAlpha;
        float m_TitleAlpha;
        float m_BackdropAlpha;
        string m_ShownHint = string.Empty;
        string m_ShownAlert = string.Empty;
        string m_ShownTitle = string.Empty;

        // LazyGaze: 글자판이 있는 방향(머리 기준), 따라가는 중인지
        Vector3 m_Direction = Vector3.forward;
        bool m_Following;
        // 접기: 지금 hint가 처음 보인 시각, 접혔는지, 마지막 입력 시각
        float m_HintShownSince;
        bool m_Collapsed;
        float m_LastActivity;
        float m_Dim = 1f;
        float m_DimTarget = 1f;
        float m_Collapse;
        float m_Floor = float.NaN;

        const float k_FadeSpeed = 4f;

        public void Init(ConstellationConfig config, Transform head)
        {
            m_Config = config;
            m_Head = head;
            m_Elevation = config.guideElevationIdle;

            m_Panel = new GameObject("Guide Panel").transform;
            m_Panel.SetParent(transform, false);

            float size = config.guideTextSize;
            Vector2 box = new Vector2(size * 26f, size * 3f);
            m_Title = TextFactory.Create("Title", m_Panel, size * 2.2f, new Vector2(size * 40f, size * 4f), TextAlignmentOptions.Center, config.textAccentColor);
            m_Title.transform.localPosition = new Vector3(0f, size * 3.4f, 0f);
            // 제목은 한 줄로 둔다. 두 줄로 꺾이면 아래 줄이 안내 문구와 겹친다. 길면 글자를 줄인다.
            m_Title.textWrappingMode = TextWrappingModes.NoWrap;
            TextFactory.EnableAutoSize(m_Title, size * 1.4f, size * 2.2f);
            m_Hint = TextFactory.Create("Hint", m_Panel, size, box, TextAlignmentOptions.Center, config.textColor);
            m_Hint.transform.localPosition = Vector3.zero;
            m_Alert = TextFactory.Create("Alert", m_Panel, size * 1.1f, box, TextAlignmentOptions.Center, config.textAccentColor);
            m_Alert.transform.localPosition = new Vector3(0f, -size * 2.4f, 0f);

            // 글자 뒤의 반투명한 띠. 밝은 별이나 은하수 위에서도 글자가 읽히게 한다.
            m_Backdrop = VisualFactory.CreatePanel("Guide Backdrop", m_Panel, new Vector2(size * 20f, size * 2.4f), new Color(0.02f, 0.03f, 0.09f, 0.6f), null);
            m_Backdrop.transform.localPosition = new Vector3(0f, 0f, 0.01f);
            m_BackdropMaterial = m_Backdrop.sharedMaterial;
            m_Backdrop.enabled = false;

            // 접혔을 때 남는 작은 별. 다시 할 일이 생기거나 한동안 멈춰 있으면 글자로 펼쳐진다.
            m_CollapsedIcon = GlowSprite.Create("Guide Collapsed", m_Panel, size * 0.9f, config.textAccentColor, 1.2f);
            m_CollapsedIcon.SetVisible(false);

            // 주소를 굵게(<b>) 보여 주는 문구가 있다.
            m_Title.richText = true;
            m_Hint.richText = true;
            m_Alert.richText = true;

            m_Title.alpha = 0f;
            m_Hint.alpha = 0f;
            m_Alert.alpha = 0f;
        }

        bool LazyGaze
        {
            get { return m_Config.guideFollowMode == GuideFollowMode.LazyGaze; }
        }

        /// <summary>큰 제목(대기 화면). 빈 문자열이면 숨긴다.</summary>
        public void SetTitle(string text)
        {
            m_TitleText = text ?? string.Empty;
        }

        /// <summary>지금 할 일 안내. 빈 문자열이면 숨긴다.</summary>
        public void SetHint(string text)
        {
            m_HintText = text ?? string.Empty;
        }

        /// <summary>상황이 풀릴 때까지 계속 보이는 알림(손 인식 실패, 무입력).</summary>
        public void SetAlert(string text)
        {
            m_StickyAlert = text ?? string.Empty;
        }

        public void ClearAlert()
        {
            m_StickyAlert = string.Empty;
        }

        /// <summary>잠깐 보였다 사라지는 알림(별 부족, 별 초과).</summary>
        public void FlashAlert(string text, float seconds)
        {
            m_FlashAlert = text ?? string.Empty;
            m_FlashUntil = Time.unscaledTime + seconds;
        }

        /// <summary>모든 문구를 지운다.</summary>
        public void ClearAll()
        {
            m_TitleText = string.Empty;
            m_HintText = string.Empty;
            m_StickyAlert = string.Empty;
            m_FlashAlert = string.Empty;
        }

        /// <summary>글자판의 높이 각도(도). Horizon 방식에서만 쓴다.</summary>
        public void SetElevation(float degrees)
        {
            m_Elevation = degrees;
        }

        /// <summary>
        /// 안내가 이 높이(도)보다 내려가지 않게 한다. 고르기 버튼이 떠 있을 때, 버튼을 보려고 내려다봐도
        /// 시선을 따라 내려온 자막이 버튼을 덮지 않게 버튼 위에 붙잡아 둔다. NaN이면 풀린다.
        /// </summary>
        public void SetFloor(float degrees)
        {
            m_Floor = degrees;
        }

        public void ClearFloor()
        {
            m_Floor = float.NaN;
        }

        /// <summary>마지막으로 체험자가 무언가를 한 시각(접힌 안내를 다시 펼치는 데 쓴다).</summary>
        public void SetLastActivity(float time)
        {
            m_LastActivity = time;
        }

        /// <summary>
        /// 글자 밝기(0~1). 별을 잇는 동안처럼 글자가 방해가 될 때 낮춘다.
        /// </summary>
        public void SetDim(float brightness)
        {
            m_DimTarget = Mathf.Clamp01(brightness);
        }

        void LateUpdate()
        {
            if (m_Config == null || m_Head == null)
                return;

            if (LazyGaze)
                FollowGaze();
            else
                FollowHorizon();

            string alert = m_StickyAlert;
            if (m_FlashAlert.Length > 0)
            {
                if (Time.unscaledTime < m_FlashUntil)
                    alert = m_FlashAlert;
                else
                    m_FlashAlert = string.Empty;
            }

            float dt = Time.unscaledDeltaTime;
            m_Dim = Mathf.MoveTowards(m_Dim, m_DimTarget, dt * 2f);
            UpdateCollapse(alert);

            float hintVisibility = m_Dim * (1f - m_Collapse);
            Fade(m_Title, m_TitleText, ref m_ShownTitle, ref m_TitleAlpha, dt, 1f);
            Fade(m_Hint, m_HintText, ref m_ShownHint, ref m_HintAlpha, dt, hintVisibility);
            // 경고는 흐리게 하거나 접지 않는다(읽어야 하는 내용이다).
            Fade(m_Alert, alert, ref m_ShownAlert, ref m_AlertAlpha, dt, 1f);
            UpdateBackdrop(dt, hintVisibility);
        }

        // 같은 안내가 오래 떠 있으면 작은 별로 접는다. 문구가 바뀌거나, 경고가 뜨거나, 한동안 아무것도 안 하면 다시 펼친다.
        void UpdateCollapse(string alert)
        {
            if (m_ShownHint != m_HintText)
            {
                m_HintShownSince = Time.unscaledTime;
                m_Collapsed = false;
            }

            bool canCollapse = LazyGaze && m_Config.guideCollapseBaseSeconds > 0f && m_ShownHint.Length > 0 && m_TitleText.Length == 0;
            float readTime = m_Config.guideCollapseBaseSeconds + m_ShownHint.Length * m_Config.guideCollapsePerCharSeconds;
            if (!canCollapse || alert.Length > 0)
            {
                m_Collapsed = false;
            }
            else if (!m_Collapsed && Time.unscaledTime - m_HintShownSince >= readTime && Time.unscaledTime - m_LastActivity < m_Config.guideReexpandIdleSeconds)
            {
                m_Collapsed = true;
            }
            else if (m_Collapsed && Time.unscaledTime - m_LastActivity >= m_Config.guideReexpandIdleSeconds)
            {
                // 멈춰 있다: 무엇을 해야 하는지 다시 보여 준다.
                m_Collapsed = false;
                m_HintShownSince = Time.unscaledTime;
            }

            m_Collapse = Mathf.MoveTowards(m_Collapse, m_Collapsed ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            bool showIcon = m_Collapse > 0.02f && m_ShownHint.Length > 0;
            m_CollapsedIcon.SetVisible(showIcon);
            if (showIcon)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 2.4f);
                m_CollapsedIcon.SetIntensity(1.2f * m_Collapse * pulse * m_Dim);
            }
        }

        void UpdateBackdrop(float dt, float hintVisibility)
        {
            bool any = m_ShownHint.Length > 0 || m_ShownAlert.Length > 0;
            float target = any && LazyGaze ? Mathf.Max(m_HintAlpha * hintVisibility, m_AlertAlpha) : 0f;
            m_BackdropAlpha = Mathf.MoveTowards(m_BackdropAlpha, target, dt * k_FadeSpeed);
            m_Backdrop.enabled = m_BackdropAlpha > 0.01f;
            if (!m_Backdrop.enabled)
                return;

            // 글자 크기에 맞춰 띠를 키운다. 여러 줄(주소 안내 등)이면 줄 수만큼 높이를 늘려 글자가 띠 밖으로 나가지 않게 한다.
            float size = m_Config.guideTextSize;
            float pad = size * 0.8f;
            float hintW, hintH, alertW, alertH;
            Measure(m_Hint, out hintW, out hintH);
            Measure(m_Alert, out alertW, out alertH);
            float width = Mathf.Max(hintW, alertW) + pad * 2f;
            width = Mathf.Clamp(width, size * 6f, m_Hint.rectTransform.sizeDelta.x * m_Hint.transform.localScale.x + pad * 2f);
            // 글자는 가운데 정렬이라 hint는 0을 중심으로, alert는 그 아래(alert 위치)를 중심으로 위아래로 퍼진다.
            float hintY = m_Hint.transform.localPosition.y;
            float alertY = m_Alert.transform.localPosition.y;
            float top = float.MinValue, bottom = float.MaxValue;
            if (hintH > 0f) { top = Mathf.Max(top, hintY + hintH * 0.5f); bottom = Mathf.Min(bottom, hintY - hintH * 0.5f); }
            if (alertH > 0f) { top = Mathf.Max(top, alertY + alertH * 0.5f); bottom = Mathf.Min(bottom, alertY - alertH * 0.5f); }
            if (top < bottom)
            {
                top = size * 0.6f;
                bottom = -size * 0.6f;
            }
            float height = Mathf.Max(top - bottom + pad * 1.4f, size * 2.4f);
            m_Backdrop.transform.localScale = new Vector3(width, height, 1f);
            m_Backdrop.transform.localPosition = new Vector3(0f, (top + bottom) * 0.5f, 0.01f);
            Color color = new Color(0.02f, 0.03f, 0.09f, 0.6f * m_BackdropAlpha);
            m_BackdropMaterial.SetColor(VisualFactory.ColorId, color);
        }

        // 글상자 너비에서 줄을 바꿨을 때 실제로 차지하는 크기(m). 보이지 않으면 0.
        static void Measure(TextMeshPro text, out float width, out float height)
        {
            width = 0f;
            height = 0f;
            if (text == null || string.IsNullOrEmpty(text.text) || text.alpha <= 0.01f)
                return;
            float boxWidth = text.rectTransform.sizeDelta.x;
            Vector2 preferred = text.GetPreferredValues(text.text, boxWidth, 0f);
            width = Mathf.Min(preferred.x, boxWidth) * text.transform.localScale.x;
            height = preferred.y * text.transform.localScale.y;
        }

        // 문구가 바뀌면 먼저 흐려졌다가 새 문구로 다시 나타난다.
        static void Fade(TextMeshPro label, string target, ref string shown, ref float alpha, float dt, float visibility)
        {
            if (shown != target)
            {
                alpha = Mathf.MoveTowards(alpha, 0f, dt * k_FadeSpeed * 2f);
                if (alpha <= 0.001f)
                {
                    shown = target;
                    label.text = target;
                }
            }
            else if (target.Length > 0)
            {
                alpha = Mathf.MoveTowards(alpha, 1f, dt * k_FadeSpeed);
            }
            else
            {
                alpha = 0f;
            }
            label.alpha = alpha * visibility;
        }

        // ---- LazyGaze: 보고 있는 곳에서 조금 아래, 크게 벗어날 때만 따라온다.
        void FollowGaze()
        {
            Vector3 forward = m_Head.forward;
            float pitch = Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 0.0001f)
                flat = new Vector3(m_Direction.x, 0f, m_Direction.z);
            if (flat.sqrMagnitude < 0.0001f)
                flat = Vector3.forward;
            flat.Normalize();

            // 대기 화면 제목은 시선 높이 가까이, 체험 중 안내는 시선에서 조금 아래.
            float offset = m_TitleText.Length > 0 ? m_Config.guideGazeOffsetIdle : m_Config.guideGazeOffset;
            float minElevation = float.IsNaN(m_Floor) ? m_Config.guideMinElevation : Mathf.Max(m_Config.guideMinElevation, m_Floor);
            float elevation = Mathf.Clamp(pitch + offset, minElevation, Mathf.Max(minElevation, m_Config.guideMaxElevation));
            Vector3 desired = Quaternion.LookRotation(flat, Vector3.up) * Quaternion.Euler(-elevation, 0f, 0f) * Vector3.forward;

            if (!m_Placed)
            {
                m_Direction = desired;
                m_Placed = true;
            }
            else
            {
                float angle = Vector3.Angle(m_Direction, desired);
                if (angle > m_Config.guideDeadzone)
                    m_Following = true;
                if (m_Following)
                {
                    float k = 1f - Mathf.Exp(-m_Config.guideFollowSpeed * Time.unscaledDeltaTime);
                    m_Direction = Vector3.Slerp(m_Direction, desired, k).normalized;
                    if (angle < 2f)
                        m_Following = false;
                }
            }

            m_Panel.position = m_Head.position + m_Direction * m_Config.guideDistance;
            m_Panel.rotation = Quaternion.LookRotation(m_Direction, Vector3.up);
        }

        // ---- Horizon(예전 방식): 고개 방향만 따라오고 높이는 고정
        void FollowHorizon()
        {
            Vector3 forward = m_Head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = m_Panel.forward;
            forward.Normalize();

            Quaternion yaw = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 direction = yaw * Quaternion.Euler(-m_Elevation, 0f, 0f) * Vector3.forward;
            Vector3 targetPosition = m_Head.position + direction * m_Config.guideDistance;

            if (!m_Placed)
            {
                m_Panel.position = targetPosition;
                m_Placed = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-m_Config.guideFollowSpeed * Time.unscaledDeltaTime);
                m_Panel.position = Vector3.Lerp(m_Panel.position, targetPosition, k);
            }

            // 글자는 읽는 사람 쪽을 봐야 하므로 머리에서 글자판으로 향하는 방향을 앞으로 둔다.
            Vector3 away = m_Panel.position - m_Head.position;
            if (away.sqrMagnitude > 0.0001f)
                m_Panel.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}
